"""Extensions du tableau de bord. Aucun identifiant de connexion dans les réponses."""
from pathlib import Path
import os, uuid
import asyncio, base64, datetime, io, json, math, re, time
from collections import deque
import discord

READ=set("""embed_emojis preferences save_preferences home channels history dm_list dm_history voice_status bot_profile guild_profile member
guild_roles community invites room_info room_roles room_perms room_hooks room_invites
admin_stats admin_security admin_events admin_audit admin_bans admin_integrations admin_media
admin_members admin_onboarding server user self channel_info role_info audit state bot_link badges
metadata list inspect test pulse pins reactors profile_plus guild_plus diagnostics threads commands
rules role_members status invite_url""".split())

class LiveClient(discord.Client):
    def __init__(self,**kw):
        super().__init__(**kw)
        self.seq=0
        self.events=deque(maxlen=256)
        self.started=time.monotonic()

    def dispatch(self,event,*args,**kw):
        super().dispatch(event,*args,**kw)
        if not args and event not in ("ready","resumed","disconnect"):return
        item=args[-1] if args else None
        channel=getattr(item,"channel_id",None)
        guild=getattr(item,"guild_id",None)
        detail=""
        if event=="message":
            channel=item.channel.id
            guild=getattr(item.guild,"id",None)
            if self.user and item.author.id==self.user.id:detail="own"
        elif event=="typing":
            channel=args[0].id
            detail=str(args[1].display_name)
        elif event=="voice_state_update":guild=args[0].guild.id
        elif event in ("guild_join","guild_remove","guild_update"):guild=item.id
        elif event.startswith(("guild_channel_","guild_role_","thread_","member_")):
            guild=getattr(getattr(item,"guild",None),"id",None)
        elif event in ("guild_emojis_update","guild_stickers_update"):guild=args[0].id
        elif event not in ("ready","resumed","disconnect","raw_message_edit","raw_message_delete",
                           "raw_bulk_message_delete","raw_poll_vote_add","raw_poll_vote_remove","raw_reaction_add","raw_reaction_remove","raw_reaction_clear","raw_reaction_clear_emoji"):return
        if event=="raw_message_delete":detail=str(item.message_id)
        self.seq+=1
        self.events.append([self.seq,event,str(guild or ""),str(channel or ""),detail])

def message_info(m):
    return dict(edited=bool(m.edited_at),pinned=m.pinned,authorId=str(m.author.id),
        refId=str(m.reference.message_id) if m.reference and m.reference.message_id else "",
        system=m.system_content if m.is_system() else "",
        mentions={str(u.id):u.display_name for u in m.mentions},
        roleRefs={str(r.id):[r.name,str(r.colour) if r.colour.value else ""] for r in m.role_mentions},
        rich=[e.to_dict() for e in m.embeds],
        stickers=[dict(name=s.name,url=str(s.url)) for s in m.stickers],
        components=[c.to_dict() for c in getattr(m,"components",[])],
        poll=dict(question=m.poll.question,answers=[[a.text,a.vote_count or 0] for a in m.poll.answers]) if m.poll else None,
        files=[dict(name=a.filename,url=a.url,size=a.size,type=a.content_type or "",spoiler=a.is_spoiler(),
                    duration=a.duration,wave=base64.b64encode(a.waveform).decode() if a.waveform else "") for a in m.attachments])

def require(ok,why="Permission insuffisante pour cette action."):
    if not ok:raise RuntimeError(why)

async def target(d,cid):
    b=d.session.bot
    c=b.get_channel(int(cid))
    if cid in d.session.inbox:
        c=c or await b.fetch_channel(int(cid))
        require(isinstance(c,discord.DMChannel))
        return c,None
    if c is None:c=await b.fetch_channel(int(cid))
    require(isinstance(c,(discord.TextChannel,discord.VoiceChannel,discord.Thread)),"Salon inaccessible.")
    p=c.permissions_for(c.guild.me)
    require(p.view_channel and p.read_message_history,"Lecture du salon ou de son historique refusée.")
    return c,p

def writable(c,p):
    return p is None or (p.send_messages_in_threads and (not c.locked or p.manage_threads) if isinstance(c,discord.Thread) else p.send_messages)

async def extended(d,op,a):
    b=d.session.bot
    if op in ("preferences","save_preferences"):
        folder=Path(os.environ["LOCALAPPDATA"])/"04052010"/"Interface"
        path=folder/(str(b.user.id)+".json")
        if op=="preferences":
            try:return json.loads(path.read_text("utf8"))
            except FileNotFoundError:return {}
            except (OSError,ValueError):raise RuntimeError("Réglages locaux illisibles.")
        require(len(a[0])<40000)
        data=json.loads(a[0])
        require(isinstance(data,dict) and set(data)<=set(("compact","light","still","width","template")))
        for key,value in data.items():
            if key=="width":require(type(value) in (float,int) and 195<=value<=410)
            elif key=="template":require(isinstance(value,dict) and len(value.get("fields",[]))<=25)
            else:require(type(value)==bool)
        folder.mkdir(exist_ok=True,parents=True)
        tmp=path.with_suffix("."+uuid.uuid4().hex+".tmp")
        tmp.write_text(json.dumps(data),"utf8")
        tmp.replace(path)
        return True
    if op=="embed_emojis":
        g=b.get_guild(int(a[0]))
        require(g and g.me,"Serveur inaccessible.")
        return [dict(name=e.name,code=str(e),url=str(e.url)) for e in g.emojis if e.is_usable()]
    if op=="pulse":
        n=int(a[0])
        events=[e for e in b.events if e[0]>n]
        if any(e[1].startswith(("member_","guild_role_")) for e in events):d.participants.clear()
        return dict(seq=b.seq,events=events,missed=b.seq-n>256,
            latency=round(1000*b.latency) if math.isfinite(b.latency) else None,
            uptime=int(time.monotonic()-b.started),readonly=d.readonly,intents=[key for key,v in b.intents if v])
    if op=="diagnostics":return list(d.audit)
    if op=="readonly":
        d.readonly=a==["1"]
        return d.readonly
    if op=="profile_plus":
        u=await b.fetch_user(int(a[0]))
        return dict(name=u.name,created=u.created_at.date().isoformat(),avatar=str(u.display_avatar.url),
            banner=str(u.banner.url) if u.banner else "",flags=[k for k,on in u.public_flags if on],
            description=(await b.application_info()).description if u.id==b.user.id else "")
    if op=="description":
        require(len(a[0])<=400)
        await (await b.application_info()).edit(description=a[0])
        return ["Description enregistrée."]
    if op=="presence":
        require(not d.session.rotation,"Arrête la rotation avant de changer l’activité.")
        status={"online":discord.Status.online,"idle":discord.Status.idle,"dnd":discord.Status.dnd,"invisible":discord.Status.invisible}[a[0]]
        kind={"playing":discord.ActivityType.playing,"listening":discord.ActivityType.listening,"watching":discord.ActivityType.watching,"competing":discord.ActivityType.competing}[a[1]]
        await b.change_presence(status=status,activity=discord.Activity(type=kind,name=a[2]) if a[2] else None)
        d.session.current=a[2]
        return ["Présence mise à jour."]
    if op=="invite_url":
        perms=discord.Permissions.none()
        for k in a:
            if k not in discord.Permissions.VALID_FLAGS:raise ValueError()
            setattr(perms,k,True)
        return [discord.utils.oauth_url(b.application_id,permissions=perms)]
    if op=="commands":
        if not hasattr(b,"command_tree"):b.command_tree=discord.app_commands.CommandTree(b)
        cmds=await b.command_tree.fetch_commands()
        return ["/"+x.name+" · "+x.description for x in cmds]
    if op in ("guild_plus","guild_leave","role_members","rules","rule_switch","guild_banner","role_move","member_kick","voice_member","channel_move","clone","sync_perms","threads","post"):
        g=b.get_guild(int(a[0]))
        require(g and g.me,"Serveur inaccessible.")
        me=g.me
        p=me.guild_permissions
        if op=="guild_plus":
            return dict(owner=str(g.owner_id),features=g.features,banner=str(g.banner.url) if g.banner else "",edit=p.manage_guild)
        if op=="guild_leave":
            require(a[1]==g.name and a[2]==str(g.id),"Nom ou ID différent.")
            await g.leave()
            return ["Serveur quitté."]
        if op=="guild_banner":
            require(p.manage_guild and "BANNER" in g.features)
            from PIL import Image
            raw=base64.b64decode(a[1],validate=True)
            require(len(raw)<=2097152)
            with Image.open(io.BytesIO(raw),formats=["JPEG","PNG","GIF","WEBP"]) as im:
                require(im.width*im.height<=16000000);im.verify()
            await g.edit(banner=raw,reason="Bot Control")
            return ["Bannière enregistrée."]
        if op=="role_members":
            r=g.get_role(int(a[1]));require(r)
            return [m.display_name+" · "+str(m.id) for m in r.members]
        if op=="role_move":
            r=g.get_role(int(a[1]));dest=g.get_role(int(a[2]))
            require(p.manage_roles and r and dest and not r.managed and not r.is_default() and not dest.is_default() and me.top_role>r and me.top_role>dest)
            await r.edit(position=dest.position,reason="Bot Control")
            return ["Position enregistrée."]
        if op in ("rules","rule_switch"):
            require(p.manage_guild)
            if op=="rules":return [dict(id=str(r.id),name=r.name,enabled=r.enabled) for r in await g.fetch_automod_rules()]
            r=await g.fetch_automod_rule(int(a[1]))
            await r.edit(enabled=a[2]=="1",reason="Bot Control")
            return ["Règle mise à jour."]
        if op in ("member_kick","voice_member"):
            m=await g.fetch_member(int(a[1]))
            require(m.id not in (g.owner_id,me.id) and me.top_role>m.top_role)
            if op=="member_kick":
                require(p.kick_members and a[2]==str(m.id) and 0<len(a[3].strip())<=300)
                await m.kick(reason=a[3]);return ["Membre expulsé."]
            require(m.voice and m.voice.channel)
            rights=m.voice.channel.permissions_for(me)
            if a[2] in ("mute","unmute"):
                require(rights.mute_members)
                await m.edit(mute=a[2]=="mute",reason="Bot Control")
            else:
                dest=g.get_channel(int(a[2])) if a[2] else None
                require(rights.move_members and (not a[2] or isinstance(dest,discord.VoiceChannel) and dest.permissions_for(me).connect))
                await m.move_to(dest,reason="Bot Control")
            return ["Vocal mis à jour."]
        c=g.get_channel(int(a[1]))
        require(c and c.permissions_for(me).view_channel)
        cp=c.permissions_for(me)
        if op=="threads":
            require(isinstance(c,(discord.ForumChannel,discord.TextChannel)) and cp.read_message_history)
            return [dict(id=str(t.id),name=t.name) async for t in c.archived_threads(limit=50) if not t.is_private()]
        if op=="post":
            require(isinstance(c,(discord.ForumChannel,discord.TextChannel)) and 0<len(a[2])<=100)
            if isinstance(c,discord.ForumChannel):
                require(cp.send_messages and 0<len(a[3])<=2000)
                await c.create_thread(name=a[2],content=a[3],allowed_mentions=discord.AllowedMentions.none())
            else:
                require(cp.create_public_threads)
                await c.create_thread(name=a[2],type=discord.ChannelType.public_thread)
            return ["Création réussie."]
        require(cp.manage_channels)
        if op=="clone":await c.clone(name=a[2],reason="Bot Control")
        elif op=="sync_perms":
            require(cp.manage_roles and c.category)
            await c.edit(sync_permissions=True,reason="Bot Control")
        else:
            dest=g.get_channel(int(a[2]))
            require(dest and dest.permissions_for(me).manage_channels and dest.category_id==c.category_id and dest.type==c.type)
            await c.move(before=dest,reason="Bot Control")
        return ["Opération effectuée."]
    c,p=await target(d,a[0])
    if op=="pins":
        return [dict(id=str(m.id),name=m.author.display_name,text=m.content[:250]) async for m in c.pins(limit=50)]
    if op in ("pin","reactors","forward"):
        m=await c.fetch_message(int(a[1]))
        if op=="reactors":
            r=next((x for x in m.reactions if str(x.emoji)==a[2]),None)
            require(r,"Réaction introuvable.")
            return [str(u) async for u in r.users(limit=100)]
        if op=="forward":
            dest,perms=await target(d,a[2]);require(p and perms and writable(dest,perms) and dest.guild==c.guild)
            await m.forward(dest)
        else:
            require(p and p.pin_messages)
            if a[2]=="1":await m.pin()
            else:await m.unpin()
        return ["Action effectuée."]
    if op=="send_poll":
        require(writable(c,p) and (p is None or p.send_polls),"Sondages non autorisés ici.")
        _,question,hours,multiple,*answers=a
        require(0<len(question.strip())<=300 and hours in ("1","4","8","24","72","168") and multiple in ("0","1"),"Question ou durée invalide.")
        require(2<=len(answers)<=10 and all(0<len(x.strip())<=55 for x in answers),"Prévois 2 à 10 réponses de 55 caractères maximum.")
        poll=discord.Poll(question=question,duration=datetime.timedelta(hours=int(hours)),multiple=multiple=="1")
        for answer in answers:poll.add_answer(text=answer)
        await c.send(poll=poll,allowed_mentions=discord.AllowedMentions.none())
        return ["Sondage envoyé."]
    if op in ("dm_edit","dm_delete"):
        require(p is None)
        m=await c.fetch_message(int(a[1]))
        require(m.author.id==b.user.id)
        if op=="dm_edit":
            require(0<len(a[2])<=2000)
            await m.edit(content=a[2],allowed_mentions=discord.AllowedMentions.none())
        else:await m.delete()
        return ["OK"]
    if op in ("publish","dm_reply","dm_react"):
        require(writable(c,p),"Envoi non autorisé dans ce salon.")
        if op!="publish":
            require(p is None)
            msg=await c.fetch_message(int(a[1]))
            if op=="dm_react":await msg.add_reaction(a[2])
            else:await msg.reply(a[2],mention_author=False,allowed_mentions=discord.AllowedMentions.none())
            return ["OK"]
        content,reply,embed,*uploads=a[1:]
        require(content.strip() or embed or uploads,"Le message est vide.")
        total=0
        require(len(content)<=2000 and len(uploads)<=10)
        files=[]
        for item in uploads:
            require(p is None or p.attach_files)
            name,raw=item.split(":",1)
            require(re.fullmatch(r"[\w .()-]{1,120}",name) and not name.endswith((".", " ")))
            data=base64.b64decode(raw,validate=True)
            require(0<len(data)<=min(10*1024**2,c.guild.filesize_limit if p else 10*1024**2))
            total+=len(data)
            require(total<=10*1024**2,"Pièces jointes trop volumineuses.")
            files.append(discord.File(io.BytesIO(data),filename=name))
        payload={}
        if embed:
            require(p is None or p.embed_links)
            obj=json.loads(embed)
            payload.update(embed_payload(obj,{f.filename for f in files}))
        if reply:payload["reference"]=await c.fetch_message(int(reply))
        if files:payload["files"]=files
        await c.send(content or None,allowed_mentions=discord.AllowedMentions.none(),**payload)
        return ["Envoyé."]
    raise ValueError()

def embed_payload(obj,filenames=()):
    from urllib.parse import urlsplit
    def link(url):
        u=urlsplit(url)
        require(u.scheme in ("http","https") and u.hostname and not u.username and not u.password and len(url)<=2048 and not any(c.isspace() for c in url),"Lien HTTP ou HTTPS invalide.")
    require(isinstance(obj,dict),"JSON invalide.")
    cards=obj.get("embeds",[obj])
    buttons=obj.get("buttons",[])
    require(isinstance(cards,list) and 1<=len(cards)<=10 and isinstance(buttons,list) and len(buttons)<=25,"Maximum 10 embeds et 25 boutons.")
    embeds=[]
    for card in cards:
        require(isinstance(card,dict) and len(card.get("fields",[]))<=25,"Maximum 25 champs par embed.")
        for key in ("author","footer","thumbnail","image"):
            item=card.get(key,{})
            for prop in ("url","icon_url"):
                if item.get(prop):
                    if prop=="url" and key in ("image","thumbnail") and item[prop].startswith("attachment://"):
                        require(item[prop][13:] in filenames,"Joins le fichier utilisé par l’image avant l’envoi.")
                        continue
                    link(item[prop])
        if card.get("url"):link(card["url"])
        require(not card.get("author") or card["author"].get("name"),"Indique le nom de l’auteur.")
        require(not card.get("footer") or card["footer"].get("text"),"Indique le texte du pied de page.")
        e=discord.Embed.from_dict(card)
        require(any(card.get(k) for k in ("title","description","author","fields","image","thumbnail","footer")),"Un embed est vide.")
        require(len(e.title or "")<=256 and len(e.description or "")<=4096 and len(e.author.name or "")<=256 and len(e.footer.text or "")<=2048,"Texte trop long.")
        require(all(0<len(f.name.strip())<=256 and 0<len(f.value.strip())<=1024 for f in e.fields),"Nom ou valeur de champ invalide.")
        embeds.append(e)
    require(sum(map(len,embeds))<=6000,"Maximum 6 000 caractères par message enrichi.")
    payload={"embed":embeds[0]} if len(embeds)==1 else {"embeds":embeds}
    if buttons:
        view=discord.ui.View(timeout=None)
        for i,spec in enumerate(buttons):
            label=spec["label"].strip()
            require(0<len(label)<=80,"Indique le texte de chaque bouton.")
            opts=dict(label=label,row=i//5,emoji=spec.get("emoji") or None)
            if spec.get("style","link")=="link":
                link(spec["url"])
                button=discord.ui.Button(url=spec["url"],**opts)
            else:
                style=spec["style"]
                require(style in ("primary","secondary","success","danger") and 0<len(spec["response"].strip())<=2000,"Réponse du bouton manquante ou trop longue.")
                button=discord.ui.Button(style=getattr(discord.ButtonStyle,style),**opts)
                async def respond(interaction,text=spec["response"]):
                    await interaction.response.send_message(text,ephemeral=True,allowed_mentions=discord.AllowedMentions.none())
                button.callback=respond
            view.add_item(button)
        payload["view"]=view
    return payload
