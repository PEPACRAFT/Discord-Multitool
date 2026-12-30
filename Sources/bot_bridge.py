"""Single official bot session. Only structured replies go to stdout."""
import asyncio, json, os, sys, re, logging
import discord, aiohttp
import davey, nacl

from pathlib import Path
from io import BytesIO
from urllib.parse import urlsplit
import uuid

def photo_details(data,t):
    from PIL import Image
    with Image.open(BytesIO(data),formats=["PNG","JPEG","GIF","WEBP"]) as im:
        if im.width*im.height>20000000:raise ValueError("size")
        lines=[f"{im.format} · {im.width} × {im.height} · {im.mode}"]
        tags=im.getexif()
        photo=tags.get_ifd(34665) if 34665 in tags else {}
        for key,label in [(271,t("Fabricant","Make")),(272,t("Modèle","Model")),(306,t("Modification","Modified")),(36867,t("Prise de vue","Date taken")),(305,t("Logiciel","Software")),(33434,t("Exposition","Exposure")),(34855,"ISO"),(37386,t("Focale","Focal length"))]:
            value=photo.get(key,tags.get(key))
            if value is not None:lines.append(label+" · "+" ".join(str(value).split())[:120])
        if len(lines)==1:lines.append(t("Aucun champ EXIF courant disponible.","No common EXIF fields available."))
        return lines

def thumbnail(data):
    from PIL import Image
    with Image.open(BytesIO(data),formats=["PNG","JPEG","GIF","WEBP"]) as im:
        if im.width*im.height>20000000:raise ValueError()
        info=f"{im.width} × {im.height} · {im.format} · {len(data)/1024:.1f} KiB"
        ext={"PNG":"png","JPEG":"jpg","GIF":"gif","WEBP":"webp"}[im.format]
        im.thumbnail((64,32))
        base=Image.new("RGB",im.size,(15,18,26))
        rgba=im.convert("RGBA")
        base.paste(rgba,mask=rgba.getchannel("A"))
        return ext,info,[base.crop((0,y,base.width,y+1)).tobytes().hex() for y in range(base.height)]

async def fetch_image(url):
    u=urlsplit(url)
    if u.scheme!="https" or u.netloc not in ("cdn.discordapp.com","media.discordapp.net") or u.fragment:
        raise ValueError("cdn")
    data=bytearray()
    async with aiohttp.ClientSession(auto_decompress=False) as client:
        async with client.get(url,allow_redirects=False) as res:
            if res.status!=200:raise ValueError("cdn")
            async for chunk in res.content.iter_chunked(65536):
                data.extend(chunk)
                if len(data)>16*1024*1024:raise ValueError("size")
    return bytes(data)

logging.disable(logging.CRITICAL)
import secrets
from aiohttp import web

import runpy,time
from collections import deque
ext=runpy.run_path(str(Path(__file__).with_name("dashboard_tools.py")))

mailmod=runpy.run_path(str(Path(__file__).with_name("announcements.py")))

class Dashboard:
    def __init__(self,session):
        self.mail=None
        self.session=session
        self.participants={}
        self.readonly=False
        self.audit=deque(maxlen=150)
        self.expiry=time.monotonic()+8*3600
        self.key=secrets.token_urlsafe(32)
        self.lock=asyncio.Lock()

    async def start(self):
        app=web.Application(client_max_size=16*1024*1024)
        app.router.add_get("/",self.index)
        app.router.add_post("/api",self.api)
        self.runner=web.AppRunner(app,access_log=None,shutdown_timeout=2)
        await self.runner.setup()
        site=web.TCPSite(self.runner,"127.0.0.1",0)
        await site.start()
        self.host="127.0.0.1:"+str(self.runner.addresses[0][1])
        return "http://"+self.host+"/#"+self.key

    async def index(self,req):
        if req.host!=self.host:raise web.HTTPForbidden()
        nonce=secrets.token_urlsafe(24)
        root=Path(__file__).parent
        page=(root/"interface.html").read_text("utf-8-sig").replace("/* DASHBOARD_JS */",(root/"dashboard.js").read_text("utf-8-sig"))
        if self.mail:page=(root/"announcements.html").read_text("utf8")
        page=page.replace("<script>",f'<script nonce="{nonce}">')
        return web.Response(text=page,content_type="text/html",headers={
            "Cache-Control":"no-store","Referrer-Policy":"no-referrer","X-Frame-Options":"DENY",
            "Content-Security-Policy":f"default-src 'none'; script-src 'nonce-{nonce}'; style-src 'unsafe-inline'; media-src https://cdn.discordapp.com https://media.discordapp.net; img-src blob: https://cdn.discordapp.com https://media.discordapp.net; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'"})

    async def api(self,req):
        if (req.host!=self.host or req.headers.get("Origin")!="http://"+self.host or
            not secrets.compare_digest(req.headers.get("X-Session","").encode(),self.key.encode())):
            raise web.HTTPForbidden()
        try:
            if time.monotonic()>self.expiry:raise RuntimeError("Session expirée. Rouvre Interface depuis la console.")
            if req.content_type!="application/json":raise ValueError()
            payload=await req.json()
            op,args=payload["op"],payload["args"]
            if not isinstance(op,str) or not re.fullmatch("[a-z_]{1,40}",op) or not isinstance(args,list) or len(args)>600 or not all(isinstance(a,str) for a in args):raise ValueError()
            async with self.lock:
                if time.monotonic()>self.expiry:raise RuntimeError("Session expirée.")
                writing=op not in ext["READ"]
                if self.readonly and writing and op!="readonly":raise RuntimeError("Lecture seule activée.")
                success=False
                try:
                    operation=self.mail.run if self.mail else self.run
                    result=await asyncio.wait_for(operation(op,args),45)
                    success=True
                finally:
                    if writing or not success:
                        self.audit.appendleft(time.strftime("%H:%M:%S")+" · "+op+(" · OK" if success else " · erreur"))
            return web.json_response({"data":result},headers={"Cache-Control":"no-store"})
        except RuntimeError as e:err=str(e)
        except discord.Forbidden as e:err={50007:"MP refusé par Discord. Vérifie les paramètres de confidentialité du destinataire.",50001:"Accès manquant.",50013:"Permissions insuffisantes."}.get(e.code,"Action interdite par Discord.")
        except discord.NotFound:err="Salon ou message introuvable."
        except discord.HTTPException as e:err=f"Discord · HTTP {e.status} · {e.code}"
        except TimeoutError:err="Délai dépassé. Vérifie le résultat avant de réessayer."
        except Exception:err="Action indisponible. Vérifie la connexion et les paramètres."
        return web.json_response({"error":err})

    async def settings(self,op,args):
        import base64,datetime
        from PIL import Image
        b=self.session.bot
        def picture(encoded):
            data=base64.b64decode(encoded,validate=True)
            if not 0<len(data)<=2*1024*1024:raise RuntimeError("Image limitée à 2 Mio.")
            with Image.open(BytesIO(data),formats=["PNG","JPEG","GIF","WEBP"]) as im:
                if im.width*im.height>16000000:raise RuntimeError("Image trop grande.")
                im.verify()
            return data
        if op=="bot_profile":
            u=await b.fetch_user(b.user.id)
            return dict(name=u.name,id=str(u.id),avatar=str(u.display_avatar.url),banner=str(u.banner.url) if u.banner else "")
        if op=="bot_edit":
            name,avatar,banner=args
            changes={}
            if name:
                if not 2<=len(name.strip())<=32:raise RuntimeError("Nom attendu : 2 à 32 caractères.")
                changes["username"]=name.strip()
            if avatar:changes["avatar"]=picture(avatar)
            if banner:changes["banner"]=picture(banner)
            if not changes:raise RuntimeError("Aucune modification.")
            updated=await b.user.edit(**changes)
            return dict(name=updated.name,avatar=str(updated.display_avatar.url))
        g=b.get_guild(int(args[0]))
        if not g or not g.me:raise RuntimeError("Serveur inaccessible.")
        me=await g.fetch_member(b.user.id)
        p=me.guild_permissions
        reason="Bot Control · gestion du serveur"
        def editable(r):
            return bool(p.manage_roles and not r.is_default() and not r.managed and me.top_role>r)
        def role_data(r):
            return dict(id=str(r.id),name=r.name,color=str(r.color) if r.color.value else "",
                        edit=editable(r),everyone=r.is_default(),managed=r.managed,hoist=r.hoist,mentionable=r.mentionable,
                        flags=[key for key,on in r.permissions if on])
        def channel_id(channel):
            return str(channel.id) if channel else ""
        def text_channel(value):
            c=g.get_channel(int(value))
            if not isinstance(c,discord.TextChannel) or not c.permissions_for(me).view_channel:
                raise RuntimeError("Salon texte inaccessible.")
            return c
        if op.startswith("room_"):
            def require(ok):
                if not ok:raise RuntimeError("Permissions insuffisantes pour cette opération.")
            def category(value):
                if not value:return None
                cat=g.get_channel(int(value))
                require(isinstance(cat,discord.CategoryChannel) and cat.permissions_for(me).manage_channels)
                return cat
            def valid_name(name):
                if not 1<=len(name.strip())<=100:raise RuntimeError("Nom attendu entre 1 et 100 caractères.")
                return name.strip()
            if op=="room_create":
                _,kind,name,parent=args
                cat=category(parent)
                require(p.manage_channels or cat is not None)
                if kind=="category":out=await g.create_category(valid_name(name),reason=reason)
                else:
                    create={"text":g.create_text_channel,"voice":g.create_voice_channel,"forum":g.create_forum,"stage":g.create_stage_channel}[kind]
                    out=await create(valid_name(name),category=cat,reason=reason)
                return str(out.id)
            c=g.get_channel_or_thread(int(args[1]))
            if not c:raise RuntimeError("Salon introuvable.")
            rights=c.permissions_for(me)
            require(rights.view_channel)
            thread=isinstance(c,discord.Thread)
            edit=rights.manage_threads if thread else rights.manage_channels
            text=isinstance(c,discord.TextChannel)
            voice=isinstance(c,(discord.VoiceChannel,discord.StageChannel))
            forum=isinstance(c,discord.ForumChannel)
            categories=[dict(id=str(k.id),name=k.name) for k in g.categories if k.permissions_for(me).view_channel]
            if op=="room_info":
                return dict(name=c.name,kind=str(c.type),edit=edit,thread=thread,topics=text or forum,voice=voice,
                    topic=getattr(c,"topic",None) or "",category=str(getattr(c,"category_id",None) or ""),categories=categories,
                    slow=getattr(c,"slowmode_delay",None),nsfw=getattr(c,"nsfw",None),
                    bitrate=getattr(c,"bitrate",0)//1000,limit=getattr(c,"user_limit",0),maxRate=int(g.bitrate_limit/1000),
                    news=c.is_news() if text and "COMMUNITY" in g.features else None,
                    archived=getattr(c,"archived",False),locked=getattr(c,"locked",False),
                    archive=getattr(c,"auto_archive_duration",getattr(c,"default_auto_archive_duration",None)),
                    canInvite=rights.create_instant_invite,manageRoles=rights.manage_roles,webhooks=rights.manage_webhooks)
            if op=="room_edit":
                require(edit)
                fields=json.loads(args[2])
                patch={}
                if "name" in fields:patch["name"]=valid_name(fields["name"])
                if "category" in fields and not thread and not isinstance(c,discord.CategoryChannel):
                    patch["category"]=category(fields["category"])
                if "topic" in fields and (text or forum):patch["topic"]=fields["topic"] or None
                if "slow" in fields and hasattr(c,"slowmode_delay"):
                    delay=int(fields["slow"])
                    if not 0<=delay<=21600:raise ValueError()
                    patch["slowmode_delay"]=delay
                if "nsfw" in fields and hasattr(c,"nsfw"):patch["nsfw"]=bool(fields["nsfw"])
                if "news" in fields and text and "COMMUNITY" in g.features:
                    patch["type"]=discord.ChannelType.news if fields["news"] else discord.ChannelType.text
                if "archive" in fields and (thread or text or forum):
                    if int(fields["archive"]) not in (60,1440,4320,10080):raise ValueError()
                    patch["auto_archive_duration" if thread else "default_auto_archive_duration"]=int(fields["archive"])
                if voice:
                    if "bitrate" in fields:
                        rate=int(fields["bitrate"])*1000
                        if not 8000<=rate<=g.bitrate_limit:raise ValueError()
                        patch["bitrate"]=rate
                    if "limit" in fields:
                        if not 0<=int(fields["limit"])<=99:raise ValueError()
                        patch["user_limit"]=int(fields["limit"])
                if thread:
                    for key in ("locked","archived"):
                        if key in fields:patch[key]=bool(fields[key])
                if not patch:raise RuntimeError("Aucune modification.")
                await c.edit(reason=reason,**patch)
                return ["Salon mis à jour."]
            if op=="room_delete":
                require(edit and args[2]==c.name)
                await c.delete(reason=reason)
                return ["Salon supprimé."]
            if thread:raise RuntimeError("Les autorisations du fil dépendent du salon parent.")
            if op=="room_roles":
                return [dict(id=str(r.id),name=r.name) for r in reversed(g.roles)]
            if op in ("room_perms","room_apply"):
                target=g.get_role(int(args[3])) if args[2]=="role" else await g.fetch_member(int(args[3]))
                if not target:raise RuntimeError("Cible introuvable.")
                overwrite=c.overwrites_for(target)
                keys=["view_channel" if k=="read_messages" else k for k,on in discord.Permissions.all_channel() if on]
                allowed=[key for key in keys if rights.manage_roles and getattr(rights,key)]
                if op=="room_perms":
                    return dict(name=target.name,values={k:getattr(overwrite,k) for k in keys},allowed=allowed)
                require(rights.manage_roles)
                for k,v in json.loads(args[4]).items():
                    require(k in allowed and (v is None or type(v)==bool))
                    setattr(overwrite,k,v)
                await c.set_permissions(target,overwrite=None if overwrite.is_empty() else overwrite,reason=reason)
                return ["Permissions enregistrées."]
            if op=="room_hooks":
                require(rights.manage_webhooks and hasattr(c,"webhooks"))
                return [dict(name=h.name,id=str(h.id),kind=h.type.name) for h in await c.webhooks()]
            if op=="room_invites":
                links=await c.invites() if rights.manage_channels else []
                return dict(create=[str(c.id)] if rights.create_instant_invite and (text or voice) else [],
                    manage=rights.manage_channels,links=[dict(code=i.code,url=i.url,channel=c.name,author=str(i.inviter or "—"),uses=i.uses,maximum=i.max_uses,expires=i.expires_at.isoformat() if i.expires_at else "") for i in links])
            if op=="room_revoke":
                require(rights.manage_channels)
                link=next((i for i in await c.invites() if i.code==args[2]),None)
                if not link:raise RuntimeError("Invitation introuvable.")
                await link.delete(reason=reason)
                return ["Invitation révoquée."]
            raise ValueError()
        if op in ("admin_onboarding","admin_welcome"):
            if "COMMUNITY" not in g.features:raise RuntimeError("Ce serveur doit d’abord activer le mode Communauté.")
            if op=="admin_welcome":
                if not p.manage_guild or not p.manage_roles:raise RuntimeError("Gérer le serveur et les rôles requis.")
                rooms=[g.get_channel(int(k)) for k in args[2:]]
                if any(not c or not c.permissions_for(me).view_channel for c in rooms):raise ValueError()
                await g.edit_onboarding(enabled=args[1]=="1",default_channels=rooms,reason=reason)
                return ["Accueil enregistré."]
            welcome=await g.onboarding()
            return dict(edit=p.manage_guild and p.manage_roles,enabled=welcome.enabled,
                channels=[str(k) for k in welcome.default_channel_ids],
                prompts=[q.title for q in welcome.prompts])
        if op=="admin_upload":
            if not (p.create_expressions or p.manage_expressions):raise RuntimeError("Créer des expressions requis.")
            _,kind,name,raw,emoji=args
            if not 2<=len(name.strip())<=30:raise RuntimeError("Nom attendu entre 2 et 30 caractères.")
            if kind=="sound":
                data=base64.b64decode(raw,validate=True)
                if len(data)>512*1024:raise RuntimeError("Son limité à 512 Kio.")
                await g.create_soundboard_sound(name=name,sound=data,reason=reason)
            elif kind=="emoji":
                await g.create_custom_emoji(name=name,image=picture(raw),reason=reason)
            elif kind=="stickers":
                file=discord.File(BytesIO(picture(raw)),filename="sticker.png")
                try:
                    await g.create_sticker(name=name,emoji=emoji,file=file,reason=reason)
                finally:file.close()
            else:raise ValueError()
            return ["Expression créée."]
        if op=="admin_stats":
            return dict(name=g.name,members=g.member_count,boosts=g.premium_subscription_count,tier=g.premium_tier,
                text=len(g.text_channels),voice=len(g.voice_channels),roles=len(g.roles),emoji=len(g.emojis),
                maxEmoji=g.emoji_limit,maxStickers=g.sticker_limit,bitrate=int(g.bitrate_limit/1000),
                created=g.created_at.date().isoformat(),features=g.features)
        if op=="admin_security":
            return dict(edit=p.manage_guild,level=g.verification_level.value,filter=g.explicit_content_filter.value,
                notifications=g.default_notifications.value,community="COMMUNITY" in g.features)
        if op=="admin_protect":
            if not p.manage_guild:raise RuntimeError("Gérer le serveur requis.")
            if "COMMUNITY" in g.features and (int(args[1])<1 or int(args[2])!=2):raise RuntimeError("Configuration incompatible avec la communauté.")
            await g.edit(verification_level=discord.VerificationLevel(int(args[1])),explicit_content_filter=discord.ContentFilter(int(args[2])),default_notifications=discord.NotificationLevel(int(args[3])),reason=reason)
            return ["Paramètres enregistrés."]
        if op=="admin_incident":
            if not p.manage_guild or args[1] not in ("invites","dms") or args[2] not in ("0","1","12","24"):raise ValueError()
            until=discord.utils.utcnow()+datetime.timedelta(hours=int(args[2])) if args[2]!="0" else None
            await g.edit(reason=reason,**{args[1]+"_disabled_until":until})
            return ["Mesure mise à jour."]
        if op=="admin_events":
            return [dict(name=e.name,date=e.start_time.isoformat(),place=e.location or getattr(e.channel,"name","—")) for e in await g.fetch_scheduled_events()]
        if op=="admin_event":
            if not (p.create_events or p.manage_events):raise RuntimeError("Permission de création d’événements requise.")
            _,name,location,start,end=args
            first,last=[datetime.datetime.fromisoformat(x) for x in (start,end)]
            if not discord.utils.utcnow()<first<last or not name.strip() or not location.strip():raise RuntimeError("Vérifie le nom, le lieu et les dates.")
            event=await g.create_scheduled_event(name=name,start_time=first,end_time=last,location=location,entity_type=discord.EntityType.external,privacy_level=discord.PrivacyLevel.guild_only,reason=reason)
            return [event.url]
        if op=="admin_audit":
            if not p.view_audit_log:raise RuntimeError("Voir les logs du serveur requis.")
            return [dict(name=e.action.name,detail=f"{e.created_at:%d/%m/%Y %H:%M} UTC · {e.user} → {e.target} · {e.reason or '—'}") async for e in g.audit_logs(limit=50)]
        if op in ("admin_bans","admin_unban"):
            if not p.ban_members:raise RuntimeError("Bannir des membres requis.")
            if op=="admin_unban":
                await g.unban(discord.Object(id=int(args[1])),reason=reason)
                return ["Bannissement levé."]
            return [dict(id=str(e.user.id),name=str(e.user),detail=e.reason or "—") async for e in g.bans(limit=100)]
        if op=="admin_integrations":
            if not p.manage_guild:raise RuntimeError("Gérer le serveur requis.")
            return [dict(name=i.name,detail=i.type) for i in await g.integrations()]
        if op in ("admin_media","admin_expression"):
            media={"emoji":g.emojis,"stickers":g.stickers}
            if args[1]=="sound":media["sound"]=await g.fetch_soundboard_sounds()
            items=media[args[1]]
            if op=="admin_expression":
                item=next((x for x in items if str(x.id)==args[2]),None)
                if not item or not p.manage_expressions or getattr(item,"managed",False):raise RuntimeError("Expression non modifiable.")
                if args[3]=="delete":await item.delete(reason=reason)
                elif args[3]=="rename" and 2<=len(args[4])<=32:await item.edit(name=args[4],reason=reason)
                else:raise ValueError()
                return ["OK"]
            return dict(create=p.create_expressions or p.manage_expressions,items=[dict(name=e.name,id=str(e.id),url=str(e.url),edit=p.manage_expressions and not getattr(e,"managed",False)) for e in items])
        if op=="admin_members":
            if not args[1]:return []
            return [dict(name=m.display_name,id=str(m.id),detail=str(m)) for m in await g.query_members(query=args[1],limit=25)]

        if op=="guild_roles":
            return dict(roles=[role_data(r) for r in reversed(g.roles)],create=p.manage_roles,available=list(dict(discord.Permissions.all())),
                        flags=[key for key,on in p if on])
        if op in ("role_save","role_delete"):
            r=g.get_role(int(args[1])) if args[1] else None
            everyone=bool(r and r.is_default() and op=="role_save")
            if not p.manage_roles or (args[1] and not everyone and (not r or not editable(r))):
                raise RuntimeError("Ce rôle est protégé ou hors de portée du bot.")
            if op=="role_delete":
                if not r or args[2]!=r.name:raise RuntimeError("Nom du rôle incorrect.")
                await r.delete(reason=reason)
                return ["Rôle supprimé."]
            _,_,name,color,hoist,mentionable,edits=args
            if not 1<=len(name.strip())<=100 or not re.fullmatch("#[0-9a-fA-F]{6}",color):raise ValueError()
            changes=dict(name=name.strip(),colour=discord.Colour(int(color[1:],16)),
                         hoist=hoist=="1",mentionable=mentionable=="1",reason=reason)
            flags=json.loads(edits)
            perms=discord.Permissions(r.permissions.value if r else 0)
            for key,value in flags.items():
                if key not in dict(discord.Permissions.all()) or not getattr(p,key) or type(value)!=bool:raise ValueError()
                if everyone and key=="administrator" and value:raise RuntimeError("Administration globale refusée pour @everyone.")
                setattr(perms,key,value)
            if everyone:changes=dict(reason=reason)
            if flags or not r:changes["permissions"]=perms
            result=await r.edit(**changes) if r else await g.create_role(**changes)
            return role_data(result)
        if op=="community":
            return dict(enabled="COMMUNITY" in g.features,admin=p.administrator,edit=p.manage_guild,
                rules=channel_id(g.rules_channel),updates=channel_id(g.public_updates_channel),
                description=g.description or "",verification=g.verification_level.value,
                filter=g.explicit_content_filter.value)
        if op=="community_save":
            _,enabled,rules,updates,description=args
            current="COMMUNITY" in g.features
            target=enabled=="1"
            if not p.manage_guild or (current!=target and not p.administrator):raise RuntimeError("Permissions insuffisantes.")
            changes={}
            if current!=target:changes["community"]=target
            if target:
                if not rules or not updates:raise RuntimeError("Sélectionne les deux salons.")
                changes.update(rules_channel=text_channel(rules),public_updates_channel=text_channel(updates))
                if len(description)>120:raise ValueError()
                if description!=(g.description or ""):changes["description"]=description or None
                if not current:
                    if g.verification_level.value<1:changes["verification_level"]=discord.VerificationLevel.low
                    changes["explicit_content_filter"]=discord.ContentFilter.all_members
            if changes:await g.edit(reason=reason,**changes)
            return ["Paramètres de communauté enregistrés."]
        if op=="invites":
            available=[str(c.id) for c in g.text_channels if c.permissions_for(me).view_channel and c.permissions_for(me).create_instant_invite]
            links=await g.invites() if p.manage_guild else []
            return dict(create=available,manage=p.manage_guild,links=[dict(code=i.code,url=i.url,channel=i.channel.name if i.channel else "—",
                author=str(i.inviter or "—"),uses=i.uses,maximum=i.max_uses,expires=i.expires_at.isoformat() if i.expires_at else "") for i in links])
        if op=="invite_create":
            c=g.get_channel(int(args[1]))
            if not isinstance(c,(discord.TextChannel,discord.VoiceChannel,discord.StageChannel)) or not c.permissions_for(me).view_channel:raise ValueError()
            age,limit=int(args[2]),int(args[3])
            if not c.permissions_for(me).create_instant_invite or not 0<=age<=604800 or not 0<=limit<=100:raise ValueError()
            return [(await c.create_invite(max_age=age,max_uses=limit,unique=True,reason=reason)).url]
        if op=="invite_revoke":
            if not p.manage_guild:raise RuntimeError("Gérer le serveur requis.")
            invite=next((i for i in await g.invites() if i.code==args[1]),None)
            if not invite:raise RuntimeError("Invitation introuvable.")
            await invite.delete(reason=reason)
            return ["Invitation révoquée."]
        if op=="voice_connect":
            c=g.get_channel(int(args[1]))
            if not isinstance(c,discord.VoiceChannel) or not c.permissions_for(me).connect or not c.permissions_for(me).view_channel:
                raise RuntimeError("Connexion vocale refusée.")
            if g.voice_client:
                if g.voice_client.channel!=c:await g.voice_client.move_to(c,timeout=15)
            elif b.voice_clients:raise RuntimeError("Déconnecte le bot de l’autre serveur avant de rejoindre ce salon.")
            else:await c.connect(timeout=20,reconnect=False,self_deaf=True,self_mute=True)
            return dict(id=str(c.id),name=c.name,guild=g.name)

        if op=="guild_profile":
            return dict(name=g.name,id=str(g.id),icon=str(g.icon.url) if g.icon else "",count=g.member_count,
                afk=g.afk_timeout,canEdit=p.manage_guild,canNick=p.change_nickname or p.manage_nicknames,
                nick=me.nick or "",roles=len(g.roles),created=g.created_at.date().isoformat(),
                permissions=[k for k,on in p if on],highest=me.top_role.name)
        if op=="guild_edit":
            if not p.manage_guild:raise RuntimeError("Permission Gérer le serveur requise.")
            _,name,icon,afk=args
            changes={}
            if name:
                if not 2<=len(name.strip())<=100:raise RuntimeError("Nom attendu : 2 à 100 caractères.")
                changes["name"]=name.strip()
            if icon:changes["icon"]=picture(icon)
            if afk:
                if int(afk) not in (60,300,900,1800,3600):raise ValueError()
                changes["afk_timeout"]=int(afk)
            if not changes:raise RuntimeError("Aucune modification.")
            updated=await g.edit(reason="Bot Control · paramètres du serveur",**changes)
            return dict(name=updated.name,icon=str(updated.icon.url) if updated.icon else "")
        m=await g.fetch_member(int(args[1]))
        myself=m.id==me.id
        lower=not myself and m.id!=g.owner_id and me.top_role>m.top_role
        canNick=bool(lower and p.manage_nicknames or myself and (p.change_nickname or p.manage_nicknames))
        canBan=bool(lower and p.ban_members)
        canMute=bool(lower and p.moderate_members and not m.bot and not m.guild_permissions.administrator)
        if op=="member_role":
            r=g.get_role(int(args[2]))
            if not lower or not r or not editable(r):raise RuntimeError("Rôle ou membre hors de portée du bot.")
            if args[3]=="add":await m.add_roles(r,reason=reason,atomic=True)
            elif args[3]=="remove":await m.remove_roles(r,reason=reason,atomic=True)
            else:raise ValueError()
            self.participants.pop((g.id,m.id),None)
            return ["Rôles mis à jour."]
        if op=="member":
            self.participants[g.id,m.id]=(asyncio.get_running_loop().time(),m)
            return dict(id=str(m.id),name=m.name,display=m.display_name,nick=m.nick or "",bot=m.bot,
                avatar=str(m.display_avatar.url),color=str(m.color) if m.color.value else "",
                roles=[dict(id=str(r.id),name=r.name,color=str(r.color) if r.color.value else "",edit=lower and editable(r)) for r in reversed(m.roles) if not r.is_default()],
                available=[role_data(r) for r in reversed(g.roles) if lower and editable(r) and r not in m.roles],
                joined=m.joined_at.date().isoformat() if m.joined_at else "",created=m.created_at.date().isoformat(),
                canKick=bool(lower and p.kick_members),voice=bool(m.voice and m.voice.channel and lower),canNick=canNick,canBan=canBan,canMute=canMute,muted=m.is_timed_out())
        if op=="member_nick" and canNick:
            nick=args[2].strip()
            if len(nick)>32:raise ValueError()
            await m.edit(nick=nick or None,reason="Bot Control · surnom")
            self.participants.pop((g.id,m.id),None)
            return ["Surnom mis à jour."]
        if op=="member_timeout" and canMute:
            minutes=int(args[2])
            if minutes not in (0,5,10,60,1440):raise ValueError()
            await m.timeout(datetime.timedelta(minutes=minutes) if minutes else None,reason="Bot Control · modération")
            return ["Délai de modération mis à jour."]
        if op=="member_ban" and canBan:
            if args[2]!=str(m.id) or not 1<=len(args[3].strip())<=300:raise RuntimeError("Vérifie l’identifiant et le motif.")
            await g.ban(m,delete_message_seconds=0,reason=args[3].strip())
            return ["Membre banni. Historique conservé."]
        raise RuntimeError("Droits insuffisants ou hiérarchie des rôles incompatible.")


    async def run(self,op,args):
        b=self.session.bot
        if not b or not b.is_ready():raise ValueError()
        if op in "embed_emojis preferences save_preferences pulse diagnostics readonly profile_plus description presence invite_url commands guild_plus guild_leave role_members rules rule_switch guild_banner role_move member_kick voice_member channel_move clone sync_perms threads post pins pin reactors forward publish send_poll dm_edit dm_delete dm_reply dm_react".split():
            return await ext["extended"](self,op,args)
        if op=="voice_status":
            return next((dict(id=str(v.channel.id),name=v.channel.name,guild=v.guild.name) for v in b.voice_clients if v.channel and v.is_connected()),None)
        if op.startswith(("admin_","room_")) or op in ("voice_connect","member_role","guild_roles","role_save","role_delete","community","community_save","invites","invite_create","invite_revoke","bot_profile","bot_edit","guild_profile","guild_edit","member","member_nick","member_timeout","member_ban"):
            return await self.settings(op,args)
        if op=="home":
            return dict(name=str(b.user),id=str(b.user.id),avatar=str(b.user.display_avatar.url),
                guilds=[dict(id=str(g.id),name=g.name,icon=str(g.icon.url) if g.icon else "") for g in b.guilds if g.me])
        if op=="channels":
            g=b.get_guild(int(args[0]))
            rows=[]
            for category,channels in g.by_category():
                if category and category.permissions_for(g.me).view_channel:
                    rows.append(dict(id=str(category.id),name=category.name,kind="category",group=category.name))
                for c in channels:
                    if not c.permissions_for(g.me).view_channel:continue
                    kind="voice" if isinstance(c,discord.VoiceChannel) else "text" if isinstance(c,discord.TextChannel) else "other"
                    perms=c.permissions_for(g.me)
                    occupants=[dict(name=m.display_name,id=str(m.id),mute=m.voice.mute or m.voice.self_mute,deaf=m.voice.deaf or m.voice.self_deaf,stream=m.voice.self_stream) for m in getattr(c,"members",[]) if m.voice and m.voice.channel==c] if kind=="voice" else []
                    rows.append(dict(id=str(c.id),name=c.name,kind=kind,occupants=occupants,type=str(c.type),write=perms.send_messages,manage=perms.manage_channels,pin=perms.pin_messages,canThread=perms.create_public_threads,canJoin=c.permissions_for(g.me).connect,parent=str(category.id) if category else "",group=category.name if category else "Salons",topic=getattr(c,"topic","") or ""))
                    for thread in getattr(c,"threads",[]):
                        if thread.permissions_for(g.me).view_channel:
                            rows.append(dict(id=str(thread.id),name="↳ "+thread.name,thread=True,write=thread.permissions_for(g.me).send_messages_in_threads,parent=str(category.id) if category else "",group=rows[-1]["group"],kind="text",topic=c.name))
            return rows
        if op=="dm_list":
            return list(self.session.inbox.values())[::-1]
        if op in ("dm_find","dm_open"):
            if not re.fullmatch(r"[0-9]{15,20}",args[0]):raise RuntimeError("Indique un ID utilisateur Discord.")
            dm=await b.create_dm(discord.Object(id=int(args[0])))
            if op=="dm_find" and not [m async for m in dm.history(limit=1)]:
                raise RuntimeError("Aucun message accessible avec cet utilisateur.")
            self.session.remember_dm(dm,dm.recipient)
            return self.session.inbox[str(dm.id)]
        if op in ("history","dm_history"):
            private=op=="dm_history"
            if private:
                if args[0] not in self.session.inbox:raise ValueError()
                c=b.get_channel(int(args[0])) or await b.fetch_channel(int(args[0]))
                if not isinstance(c,discord.DMChannel):raise ValueError()
                self.session.remember_dm(c,c.recipient,False)
            else:
                c=b.get_channel(int(args[0])) or await b.fetch_channel(int(args[0]))
                if not isinstance(c,(discord.TextChannel,discord.Thread,discord.VoiceChannel)):raise ValueError()
                perm=c.permissions_for(c.guild.me)
                if not perm.view_channel or not perm.read_message_history:raise RuntimeError("Le bot doit pouvoir voir ce salon et lire son historique.")
            before=discord.Object(id=int(args[1])) if args[1] else None
            rows=[]
            now=asyncio.get_running_loop().time()
            self.participants={k:v for k,v in self.participants.items() if now-v[0]<180}
            missing=3
            async for m in c.history(limit=40,before=before):
                ref=m.reference.resolved if m.reference else None
                author=m.author
                member=None if private else author if isinstance(author,discord.Member) else c.guild.get_member(author.id)
                if not private and member is None and not m.webhook_id:
                    key=(c.guild.id,author.id)
                    if key not in self.participants and missing:
                        missing-=1
                        try:member=await asyncio.wait_for(c.guild.fetch_member(author.id),1.5)
                        except (discord.HTTPException,TimeoutError):member=None
                        self.participants[key]=(now,member)
                    member=self.participants.get(key,(None,None))[1]
                display=member or author
                rows.append(dict(id=str(m.id),name=display.display_name,avatar=str(display.display_avatar.url),
                    uid=str(author.id) if not private and not m.webhook_id else "",
                    color=str(member.color) if member and member.color.value else "",
                    mine=m.author.id==b.user.id,bot=m.author.bot,text=m.content,time=m.created_at.isoformat(),
                    reply=(ref.author.display_name+" · "+ref.content[:140]) if isinstance(ref,discord.Message) else "",
                    **ext["message_info"](m),
                    embeds=[(e.title or "")+" "+(e.description or "") for e in m.embeds],
                    reactions=[str(r.emoji)+" "+str(r.count) for r in m.reactions]))
            return rows[::-1]
        allowed={"bot_send":2,"reply_msg":3,"edit_msg":3,"delete_msg":2,"react":3,
            "server":1,"user":1,"self":1,"channel_info":1,"role_info":1,"audit":1,"nick":2,
            "join":1,"leave":0,"state":0,"rotate":2,"stop":0,"invite_once":1,"bot_link":0,
            "badges":1,"metadata":2,"list":1,"inspect":1,"create":2,"rename":2,"test":1,"delete":1,"send":2}
        if allowed.get(op)!=len(args):raise ValueError()
        reply=await self.session.dispatch(dict(op=op,args=args,en=False))
        if not reply["ok"]:raise RuntimeError(" ".join(reply["lines"]))
        return reply["lines"]


class Session:
    def __init__(self):
        self.bot = self.gateway = self.rotation = None
        self.en = False
        self.dashboard=None
        self.owned = {}
        self.image=None
        self.assets={}
        self.current = ""
    def tr(self, fr, en):
        return en if self.en else fr
    async def stop_dashboard(self):
        if self.dashboard:
            self.dashboard.expiry=0
            await self.dashboard.runner.cleanup()
            if self.dashboard.mail:await self.dashboard.mail.stop()
            self.dashboard=None
    async def close(self):
        await self.stop_dashboard()
        if self.rotation:
            self.rotation.cancel()
            await asyncio.gather(self.rotation,return_exceptions=True)
            self.rotation=None
        if self.bot:
            await self.bot.close()
        if self.gateway:
            self.gateway.cancel()
            await asyncio.gather(self.gateway,return_exceptions=True)
        self.bot=self.gateway=None
        self.owned.clear()
        self.image=None
        self.assets.clear()
        self.current=""
    def remember_dm(self,channel,user,bump=True):
        cid=str(channel.id)
        old=self.inbox.get(cid,{})
        uid=str(user.id) if user else old.get("uid","")
        if bump:self.inbox.pop(cid,None)
        self.inbox[cid]=dict(id=cid,uid=uid,name=user.display_name if user else old.get("name",uid),
            avatar=str(user.display_avatar.url) if user else old.get("avatar",""))
        if bump:
            try:
                self.index_file.parent.mkdir(parents=True,exist_ok=True)
                temp=self.index_file.with_suffix(".tmp")
                temp.write_text(json.dumps([[v["id"],v["uid"]] for v in self.inbox.values()]))
                temp.replace(self.index_file)
            except OSError:
                if self.dashboard:self.dashboard.audit.appendleft("Index MP · écriture impossible")

    def track_dms(self):
        client=self.bot
        self.inbox={}
        self.index_file=Path(os.environ.get("LOCALAPPDATA","."))/"04052010"/"DM"/(str(client.user.id)+".json")
        try:
            for cid,uid in json.loads(self.index_file.read_text()):
                if cid.isdigit() and uid.isdigit():
                    self.inbox[cid]=dict(id=cid,uid=uid,name=uid,avatar="")
        except (OSError,ValueError,TypeError,AttributeError):pass

        @client.event
        async def on_message(message):
            if client is self.bot and isinstance(message.channel,discord.DMChannel):
                if not message.author.bot and message.content.strip().casefold()=="stop":
                    try:
                        self.subs.query("INSERT OR IGNORE INTO blocked VALUES (0,?)",message.author.id)
                        self.subs.query("DELETE FROM consent WHERE member=?",message.author.id)
                        response="Tu es désabonné de toutes les annonces de ce bot."
                    except (OSError,mailmod["sqlite3"].Error):
                        response="Désabonnement impossible. Réessaie plus tard."
                    await message.channel.send(response)
                self.remember_dm(message.channel,message.channel.recipient or (message.author if message.author!=client.user else None))

    async def login(self, secret):
        await self.close()
        secret=secret.strip() or os.environ.get("DISCORD_BOT_TOKEN","").strip()
        if not secret:raise ValueError("token")
        intents=discord.Intents.none()
        intents.dm_messages=intents.guilds=intents.voice_states=True
        intents.guild_messages=intents.polls=intents.reactions=intents.typing=intents.guild_scheduled_events=intents.emojis_and_stickers=True
        intents.members=os.environ.get("DISCORD_INTENT_MEMBERS")=="1"
        intents.message_content=os.environ.get("DISCORD_INTENT_CONTENT")=="1"
        self.bot=ext["LiveClient"](intents=intents,allowed_mentions=discord.AllowedMentions.none())
        await self.bot.login(secret)
        if not self.bot.user.bot:raise ValueError("token")
        flags=self.bot.application_flags
        if "DISCORD_INTENT_MEMBERS" not in os.environ and (flags.gateway_guild_members or flags.gateway_guild_members_limited):
            await self.bot.close()
            intents.members=True
            self.bot=ext["LiveClient"](intents=intents,allowed_mentions=discord.AllowedMentions.none(),chunk_guilds_at_startup=False)
            await self.bot.login(secret)
        self.track_dms()
        self.subs=mailmod["Subscriptions"](self.bot.user.id)
        self.bot.add_view(mailmod["SubscribePanel"](self.subs))
        self.gateway=asyncio.create_task(self.bot.connect())
        wait=asyncio.create_task(self.bot.wait_until_ready())
        try:
            done,_=await asyncio.wait([wait,self.gateway],timeout=25,return_when=asyncio.FIRST_COMPLETED)
            if self.gateway in done:await self.gateway
            if not self.bot.is_ready():raise TimeoutError()
        finally:wait.cancel()
        return [self.tr("Connecté : ","Connected: ")+str(self.bot.user),"ID : "+str(self.bot.user.id)]
    async def cycle(self,items,period):
        while True:
            for title in items:
                await self.bot.wait_until_ready()
                await self.bot.change_presence(activity=discord.Game(name=title))
                self.current=title
                await asyncio.sleep(period)
    async def command(self, op, args):
        b=self.bot
        t=self.tr
        if op=="web_stop":
            await self.stop_dashboard()
            return []
        if op=="web_start":
            if not b or not b.is_ready():raise ConnectionError()
            await self.stop_dashboard()
            self.dashboard=Dashboard(self)
            if args==["announcements"]:self.dashboard.mail=mailmod["Campaign"](self.dashboard,self.subs)
            return [await self.dashboard.start()]
        if op=="ping":return ["discord.py "+discord.__version__]
        if op=="login":return await self.login(args[0])
        if op=="logout":
            await self.close()
            return [t("Déconnecté","Disconnected")]
        if op=="hook_send":
            url,text=args
            if not re.fullmatch(r"https://discord[.]com/api/webhooks/[0-9]{15,22}/[A-Za-z0-9_-]{40,200}",url) or not 1<=len(text)<=2000:raise ValueError()
            async with aiohttp.ClientSession() as session:
                hook=discord.Webhook.from_url(url,session=session)
                message=await hook.send(text,wait=True,allowed_mentions=discord.AllowedMentions.none())
                return [t("Message envoyé · ","Message sent · ")+str(message.id)]
        if not b or not b.is_ready():raise ConnectionError()
        if op=="metadata":
            ch=await b.fetch_channel(int(args[0]))
            if not isinstance(ch,(discord.TextChannel,discord.Thread,discord.VoiceChannel)):raise ValueError()
            msg=await ch.fetch_message(int(args[1]))
            if not msg.attachments:
                return [t("Aucune pièce jointe visible. Vérifie le message et l’accès Message Content du bot.","No visible attachments. Check the message and bot Message Content access.")]
            lines=[t("Message envoyé le ","Message sent on ")+msg.created_at.strftime("%Y-%m-%d %H:%M:%S UTC")]
            budget=32*1024*1024
            for i,a in enumerate(msg.attachments,1):
                mime=a.content_type or "?"
                lines.extend(["",f"[{i}/{len(msg.attachments)}] "+" ".join(a.filename.split()),f"ID · {a.id}",f"{mime} · {a.size:,} "+t("octets","bytes")])
                if a.width and a.height:lines.append(f"{a.width} × {a.height} px")
                if getattr(a,"duration",None):lines.append(f"{a.duration:.2f} s")
                if a.description:lines.append("Description · "+" ".join(a.description.split())[:300])
                if mime.split(";")[0].lower() not in ("image/png","image/jpeg","image/gif","image/webp"):continue
                if a.size>min(budget,16*1024*1024):
                    lines.append(t("EXIF ignoré · limite de taille.","EXIF skipped · size limit."));continue
                budget-=a.size
                try:
                    data=await asyncio.wait_for(fetch_image(a.url),timeout=3)
                    lines.extend(await asyncio.to_thread(photo_details,data,t))
                except Exception:
                    lines.append(t("Détails internes indisponibles.","Embedded details unavailable."))
            return lines
        if op=="asset_list":
            g=b.get_guild(int(args[0]))
            if not g:raise ValueError("guild")
            self.assets={}
            for attr,label in [("icon",t("Icône","Icon")),("banner",t("Bannière","Banner")),("splash","Splash"),("discovery_splash","Discovery")]:
                asset=getattr(g,attr,None)
                if asset:self.assets[attr]=(label,str(asset.with_size(4096)))
            for e in g.emojis:
                self.assets[str(e.id)]=(str(e.name),str(e.url))
            return [k+"\t"+v[0] for k,v in self.assets.items()]
        if op=="badges":
            u=await b.fetch_user(int(args[0]))
            flags=[name.replace("_"," ").title() for name,on in u.public_flags if on]
            return ["@"+u.name]+(flags or [t("Aucun badge public renvoyé.","No public badges returned.")])+[t("Indicateurs publics de l’API uniquement.","Public API flags only.")]
        if op=="asset_save":
            if not self.image:raise ValueError()
            data,ext,stem=self.image
            folder=Path("Sorties")/"Discord"
            folder.mkdir(parents=True,exist_ok=True)
            dest=folder/(stem+"-"+uuid.uuid4().hex[:8]+"."+ext)
            with dest.open("xb") as file:file.write(data)
            return [t("Enregistré dans ","Saved to ")+str(dest)]
        if op in ("avatar","banner","assets","cdn"):
            self.image=None
            stem=op
            if op in ("avatar","banner"):
                u=await b.fetch_user(int(args[0]))
                asset=u.display_avatar if op=="avatar" else u.banner
                if not asset:return [t("Aucune bannière accessible.","No banner available.")]
                url=str(asset.with_size(4096))
                stem+=f"-{u.id}"
            elif op=="assets":
                if args[1] not in self.assets:raise ValueError()
                url=self.assets[args[1]][1]
                stem+="-"+str(int(args[0]))+"-"+args[1]
            else:url=args[0]
            data=await fetch_image(url)
            try:ext,info,rows=await asyncio.to_thread(thumbnail,data)
            except Exception:raise ValueError("format")
            self.image=(data,ext,stem)
            return ["@image",info]+rows
        if op=="targets":
            kind=args[0]
            rows=[]
            for g in b.guilds:
                if kind=="guild":
                    rows.append((g.name,g.id))
                    continue
                if kind=="role":
                    rows.extend((g.name+" / "+r.name,r.id) for r in g.roles)
                    continue
                for c in g.channels:
                    if kind=="voice" and not isinstance(c,discord.VoiceChannel):continue
                    if kind=="text" and not isinstance(c,discord.TextChannel):continue
                    if not g.me or not c.permissions_for(g.me).view_channel:continue
                    rows.append((g.name+" / "+c.name,c.id))
            return [str(i)+"\t"+label.replace("\t"," ") for label,i in sorted(rows)]
        if op=="bot_link":
            return [discord.utils.oauth_url(b.application_id,scopes=("bot",))]
        if op=="invite_once":
            c=await b.fetch_channel(int(args[0]))
            if not isinstance(c,discord.TextChannel):raise ValueError()
            invite=await c.create_invite(max_age=3600,max_uses=1,unique=True)
            return [invite.url]
        if op=="channel_info":
            c=await b.fetch_channel(int(args[0]))
            if not getattr(c,"guild",None):raise ValueError()
            return [c.guild.name+" / "+c.name,"ID : "+str(c.id),"Type : "+str(c.type)]
        if op=="role_info":
            rid=int(args[0])
            r=next((g.get_role(rid) for g in b.guilds if g.get_role(rid)),None)
            if not r:raise ValueError()
            return [r.guild.name+" / "+r.name,"ID : "+str(r.id),str(r.colour),"Permissions : "+str(r.permissions.value)]
        if op=="bot_send":
            channel=await b.fetch_channel(int(args[0]))
            if not isinstance(channel,(discord.TextChannel,discord.Thread,discord.VoiceChannel)) or not 1<=len(args[1])<=2000:raise ValueError()
            message=await channel.send(args[1],allowed_mentions=discord.AllowedMentions.none())
            return [t("Message envoyé · ","Message sent · ")+str(message.id)]
        if op=="servers":return [str(g.id)+"   "+g.name for g in b.guilds] or [t("Aucun serveur","No servers")]
        if op=="server":
            g=await b.fetch_guild(int(args[0]),with_counts=True)
            return [g.name,"ID : "+str(g.id),t("Création : ","Created: ")+g.created_at.strftime("%Y-%m-%d UTC"),t("Membres ≈ ","Members ≈ ")+str(g.approximate_member_count),t("En ligne ≈ ","Online ≈ ")+str(g.approximate_presence_count),t("Rôles : ","Roles: ")+str(len(g.roles)),t("Boosts : ","Boosts: ")+str(g.premium_subscription_count)]
        if op=="self":
            u=await b.fetch_user(int(args[0]))
            yes,no=t("oui","yes"),t("non","no")
            badges=[name for name,active in u.public_flags if active]
            out=[t("Vue publique renvoyée au bot","Public view returned to the bot"),
                 "@"+u.name+"  ·  "+u.display_name, "ID : "+str(u.id),
                 t("Compte créé le ","Account created ")+u.created_at.strftime("%Y-%m-%d UTC"),
                 t("Avatar personnalisé : ","Custom avatar: ")+(yes if u.avatar else no),
                 t("Bannière : ","Banner: ")+(yes if u.banner else no),
                 t("Indicateurs publics : ","Public flags: ")+(", ".join(badges) or "—"),
                 t("Cette vue ne couvre pas les bios, connexions ou profils de serveur.","This view excludes bios, connections and server profiles.")]
            if u.avatar:out.append(t("Évite de réutiliser une photo identifiable sur plusieurs services.","Avoid reusing an identifiable photo across services."))
            if u.global_name:out.append(t("Vérifie que ton nom affiché ne révèle pas ton identité.","Check that your display name does not reveal your identity."))
            return out
        if op=="audit":
            g=b.get_guild(int(args[0]))
            if g is None or g.me is None:raise ValueError("guild")
            roles=await g.fetch_roles()
            return self.audit_roles(g,roles)
        if op=="user":
            u=await b.fetch_user(int(args[0]))
            return [u.display_name,"@"+u.name,"ID : "+str(u.id),t("Création : ","Created: ")+u.created_at.strftime("%Y-%m-%d %H:%M UTC"),"Bot" if u.bot else t("Utilisateur","User"),str(u.display_avatar.url)]
        if op=="nick":
            guild=b.get_guild(int(args[0]))
            if not guild or not guild.me:raise ValueError("guild")
            if len(args[1])>32:raise ValueError()
            await guild.me.edit(nick=args[1] or None)
            return [t("Surnom mis à jour sur ","Nickname updated on ")+guild.name]
        if op in ("reply_msg","edit_msg","delete_msg"):
            ch=await b.fetch_channel(int(args[0]))
            if not isinstance(ch,(discord.TextChannel,discord.Thread,discord.VoiceChannel)):raise ValueError()
            msg=await ch.fetch_message(int(args[1]))
            if op!="reply_msg" and msg.author.id!=b.user.id:
                raise ValueError("author")
            if op=="delete_msg":
                await msg.delete()
                return [t("Message supprimé.","Message deleted.")]
            if not 1<=len(args[2].strip())<=2000:raise ValueError()
            mentions=discord.AllowedMentions.none()
            if op=="reply_msg":
                sent=await msg.reply(args[2],mention_author=False,allowed_mentions=mentions)
                return [t("Réponse envoyée · ","Reply sent · ")+str(sent.id)]
            await msg.edit(content=args[2],allowed_mentions=mentions)
            return [t("Message modifié.","Message edited.")]
        if op=="react":
            ch=await b.fetch_channel(int(args[0]))
            if not isinstance(ch,(discord.TextChannel,discord.Thread,discord.VoiceChannel)):raise ValueError()
            msg=await ch.fetch_message(int(args[1]))
            await msg.add_reaction(args[2])
            return [t("Réaction ajoutée","Reaction added")]
        if op=="join":
            channel=await b.fetch_channel(int(args[0]))
            if not isinstance(channel,discord.VoiceChannel) or b.voice_clients:raise ValueError("voice")
            await channel.connect(timeout=20,reconnect=False,self_deaf=True,self_mute=True)
            return [t("Salon rejoint : ","Joined: ")+channel.name]
        if op=="leave":
            for vc in b.voice_clients:await vc.disconnect(force=True)
            return [t("Vocal déconnecté","Voice disconnected")]
        if op in ("rotate","stop"):
            if op=="rotate":
                items=[s.strip() for s in args[0].split("|") if s.strip()]
                period=int(args[1])
                if not items or len(items)>10 or max(map(len,items))>128 or not 60<=period<=86400:raise ValueError()
            if self.rotation:
                self.rotation.cancel()
                await asyncio.gather(self.rotation,return_exceptions=True)
                self.rotation=None
            self.current=""
            if op=="stop":
                await b.change_presence(activity=None)
                return [t("Rotation arrêtée","Rotation stopped")]
            await b.change_presence(activity=discord.Game(name=items[0]))
            self.current=items[0]
            async def delayed():
                await asyncio.sleep(period)
                await self.cycle(items[1:]+items[:1],period)
            self.rotation=asyncio.create_task(delayed())
            return [t("Rotation active : ","Rotation active: ")+str(len(items))+" / "+str(period)+" s",items[0]]
        if op=="state":
            return [str(b.user),t("Activité : ","Activity: ")+(self.current or "—"),t("Vocal : ","Voice: ")+", ".join(v.channel.name for v in b.voice_clients)]
        if op in ("create","list"):
            ch=await b.fetch_channel(int(args[0]))
            if not isinstance(ch,discord.TextChannel):raise ValueError()
            if op=="create":
                if not 1<=len(args[1])<=80:raise ValueError()
                hook=await ch.create_webhook(name=args[1])
                self.owned[hook.id]=hook
                return [t("Webhook créé : ","Webhook created: ")+hook.name,"ID : "+str(hook.id)]
            hooks=await ch.webhooks()
            return [str(h.id)+"   "+str(h.name) for h in hooks if h.user and h.user.id==b.user.id] or [t("Aucun webhook créé par ce bot.","No webhooks created by this bot.")]
        if op in ("rename","delete","test","send","inspect"):
            hook=await b.fetch_webhook(int(args[0]))
            if not (hook.user and hook.user.id==b.user.id or hook.id in self.owned):raise PermissionError()
            if op=="inspect":
                channel=await b.fetch_channel(hook.channel_id)
                perms=channel.permissions_for(channel.guild.me)
                out=[t("Nom : ","Name: ")+str(hook.name),"ID : "+str(hook.id),
                     t("Serveur : ","Server: ")+channel.guild.name,
                     t("Salon : ","Channel: ")+channel.name+" · "+str(hook.channel_id),
                     "Type : "+hook.type.name,t("Création : ","Created: ")+hook.created_at.strftime("%Y-%m-%d UTC"),
                     t("Droits du bot dans ce salon","Bot permissions in this channel")]
                for name,fr,en in [("view_channel","Voir le salon","View channel"),("manage_webhooks","Gérer les webhooks","Manage webhooks"),("send_messages","Envoyer des messages","Send messages"),("administrator","Administrateur","Administrator")]:
                    out.append(t(fr,en)+" : "+(t("oui","yes") if getattr(perms,name) else t("non","no")))
                out.extend([t("Ces droits sont ceux du bot, pas du lien webhook.","These are bot permissions, not webhook URL permissions."),
                            t("Le lien est secret. Remplace le webhook si ce lien a circulé.","The URL is secret. Replace the webhook if its URL leaked.")])
                return out
            if op=="rename":
                if not 1<=len(args[1])<=80:raise ValueError()
                await hook.edit(name=args[1])
                return [t("Webhook renommé","Webhook renamed")]
            if op=="delete":
                await hook.delete()
                self.owned.pop(hook.id,None)
                return [t("Webhook supprimé","Webhook deleted")]
            if op=="test":
                return [t("Webhook accessible","Webhook accessible"),str(hook.name),t("Salon : ","Channel: ")+str(hook.channel_id),t("Test sans envoi","Read-only test")]
            if not 1<=len(args[1])<=2000:raise ValueError()
            message=await hook.send(args[1],wait=True,allowed_mentions=discord.AllowedMentions.none())
            return [t("Message envoyé · ID ","Sent · ID ")+str(message.id)]
        raise ValueError()
    def audit_roles(self,g,roles):
        t=self.tr
        checks=[("administrator","Administrateur","Administrator"),("manage_guild","Gérer le serveur","Manage server"),
                ("manage_roles","Gérer les rôles","Manage roles"),("manage_channels","Gérer les salons","Manage channels"),
                ("manage_webhooks","Gérer les webhooks","Manage webhooks"),("ban_members","Bannir","Ban"),
                ("kick_members","Expulser","Kick"),("moderate_members","Exclure temporairement","Timeout"),
                ("mention_everyone","Mentions globales","Mention everyone"),("manage_messages","Gérer les messages","Manage messages")]
        findings=[]
        for role in roles:
            flags=[t(fr,en) for attr,fr,en in checks if getattr(role.permissions,attr)]
            if not flags:continue
            category=0 if role.is_default() else 1 if role.permissions.administrator else 2
            label=[t("PRIORITAIRE","PRIORITY"),"ADMIN",t("À VALIDER","REVIEW")][category]
            findings.append((category,"["+label+"] "+role.name+" : "+", ".join(flags)))
        out=[g.name+" · "+str(len(roles))+t(" rôles examinés"," roles reviewed"),
             t("Rôles à examiner : ","Roles to review: ")+str(len(findings))]
        if g.me.guild_permissions.administrator:
            out.append(t("Le bot est administrateur. Privilégie des droits ciblés.","Bot is administrator. Prefer specific permissions."))
        if any(c==0 for c,_ in findings):
            out.append(t("Retire les droits sensibles de @everyone après vérification.","Review and remove sensitive permissions from @everyone."))
        out.extend(line for _,line in sorted(findings))
        out.append(t("Vérifie la nécessité de chaque droit. Aucun changement appliqué.","Confirm each permission is needed. No changes were made."))
        out.append(t("Périmètre : droits de base des rôles, hors dérogations de salon et cumul individuel.","Scope: base role grants only, excluding channel overrides and combined member roles."))
        return out
    async def dispatch(self,data):
        self.en=data.get("en",False)
        t=self.tr
        try:
            lines=await asyncio.wait_for(self.command(data["op"],data["args"]),45)
            return {"ok":True,"lines":lines}
        except discord.PrivilegedIntentsRequired:msg=t("Intent privilégié refusé. Vérifie le portail développeur ou désactive la variable locale.","Privileged intent refused. Check the developer portal or disable the local variable.")
        except discord.LoginFailure:msg=t("Jeton de bot refusé.","Bot token rejected.")
        except discord.HTTPException as e:msg=f"Discord HTTP {e.status} · {e.code} "+{403:t("Permission manquante","Missing permission"),404:t("Introuvable","Not found"),429:t("Limite atteinte","Rate limited")}.get(e.status,"")
        except PermissionError:msg=t("Seuls les webhooks créés par ce bot sont gérés.","Only this bot's webhooks are supported.")
        except TimeoutError:msg=t("Délai dépassé. Vérifie le résultat avant de réessayer.","Timeout. Check the result before retrying.")
        except ConnectionError:msg=t("Connecte ton bot avec B.","Connect your bot with B.")
        except ValueError as e:msg={"cdn":t("Lien CDN Discord invalide, expiré ou inaccessible.","Invalid, expired or unavailable Discord CDN URL."),"format":t("Image invalide ou trop grande (20 Mpx max).","Invalid image or over 20 MP."),"size":t("Limite de 16 Mio.","16 MiB limit."),"author":t("Seuls les messages du bot actif peuvent être modifiés ou supprimés.","Only the active bot’s own messages can be edited or deleted."),"guild":t("Serveur non accessible au bot.","Server unavailable to this bot."),"voice":t("Choisis un salon vocal et quitte toute connexion existante.","Select a voice channel and disconnect first."),"token":t("Jeton du bot requis.","Bot token required.")}.get(str(e),t("Valeur ou identifiant invalide.","Invalid value or ID."))
        except Exception as e:msg=t("Erreur : ","Error: ")+type(e).__name__
        if data.get("op")=="login":await self.close()
        return {"ok":False,"lines":[msg]}
async def main():
    session=Session()
    try:
        while True:
            line=await asyncio.to_thread(sys.stdin.buffer.readline)
            if not line:break
            result=await session.dispatch(json.loads(line))
            print(json.dumps(result,ensure_ascii=True),flush=True)
    finally:await session.close()
if __name__=="__main__":asyncio.run(main())
