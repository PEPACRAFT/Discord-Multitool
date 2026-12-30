"""Annonces privées sur inscription volontaire, par bot et serveur."""
import asyncio, discord, time, os, sqlite3, secrets
from contextlib import closing
from pathlib import Path


class Subscriptions:
    def __init__(self,bot_id,root=None):
        self.path=Path(root or os.environ["LOCALAPPDATA"])/"04052010"/"Subscriptions"/(str(bot_id)+".sqlite")

    def query(self,sql,*params):
        self.path.parent.mkdir(exist_ok=True,parents=True)
        with closing(sqlite3.connect(self.path,timeout=1)) as db,db:
            db.execute("CREATE TABLE IF NOT EXISTS consent (guild INTEGER, member INTEGER, PRIMARY KEY(guild,member))")
            db.execute("CREATE TABLE IF NOT EXISTS blocked (guild INTEGER, member INTEGER, PRIMARY KEY(guild,member))")
            return db.execute(sql,params).fetchall()

    def change(self,gid,uid,enabled):
        self.query("DELETE FROM blocked WHERE guild=? AND member=?" if enabled else
                   "INSERT OR IGNORE INTO blocked VALUES (?,?)",gid,uid)
        self.query("INSERT OR IGNORE INTO consent VALUES (?,?)" if enabled else
                   "DELETE FROM consent WHERE guild=? AND member=?",gid,uid)

    def members(self,gid):
        if not self.path.exists():return []
        return [r[0] for r in self.query("SELECT member FROM consent WHERE guild=?",gid)]

    def active(self,gid,uid):
        return self.path.exists() and bool(self.query("SELECT 1 FROM consent WHERE guild=? AND member=?",gid,uid))


class SubscribePanel(discord.ui.View):
    def __init__(self,store):
        super().__init__(timeout=None)
        self.store=store

    async def update(self,interaction,enabled):
        if not interaction.guild_id or interaction.user.bot:return
        try:
            self.store.change(interaction.guild_id,interaction.user.id,enabled)
            text="Tu recevras les annonces de ce serveur en MP." if enabled else "Tu ne recevras plus les annonces de ce serveur."
        except (sqlite3.Error,OSError):
            text="Enregistrement impossible. Réessaie plus tard."
        await interaction.response.send_message(text,ephemeral=True)

    @discord.ui.button(label="Recevoir les annonces en MP",style=discord.ButtonStyle.primary,custom_id="0405:subscribe")
    async def subscribe(self,interaction,button):
        await self.update(interaction,True)

    @discord.ui.button(label="Me désabonner",custom_id="0405:unsubscribe")
    async def unsubscribe(self,interaction,button):
        await self.update(interaction,False)


class Campaign:
    def __init__(self,dashboard,store):
        self.dashboard=dashboard
        self.bot=dashboard.session.bot
        self.store=store
        self.task=None
        self.plan=None
        self.state={"phase":"idle"}

    async def stop(self):
        if self.task and not self.task.done():
            self.task.cancel()
            await asyncio.gather(self.task,return_exceptions=True)
            self.state["phase"]="stopped"
        self.plan=None

    def guild(self,gid):
        g=self.bot.get_guild(int(gid))
        if not g or not g.me or g.unavailable:raise RuntimeError("Serveur indisponible.")
        return g

    async def mode(self,g):
        matches=[r for r in g.roles if getattr(r,"name","").casefold()=="dmall"]
        if not matches:return None
        if len(matches)!=1 or matches[0].managed:
            raise RuntimeError("Il faut un seul rôle dmall, non géré par une intégration.")
        role=matches[0]
        if not self.bot.intents.members:
            raise RuntimeError("Accès aux membres inactif. Dans le portail développeur Discord, ouvre ton application → Bot → Privileged Gateway Intents → Server Members Intent. Enregistre puis ferme et relance Pseudo.exe. Vérifie aussi que DISCORD_INTENT_MEMBERS ne vaut pas 0.")
        config=await g.onboarding()
        assignments=[(q,o) for q in config.prompts for o in q.options if role.id in o.role_ids]
        if config.enabled and len(assignments)==1:
            q,o=assignments[0]
            if q.in_onboarding and o.title.strip().casefold()=="recevoir les annonces en mp" and (not q.required or (q.single_select and any(x.title.strip().casefold()=="non" for x in q.options))):
                return role.id
        raise RuntimeError("Dans l’accueil Discord, crée une question facultative avec le choix « Recevoir les annonces en MP » attribuant dmall. Réserve ce rôle à ce seul choix volontaire.")

    def subscribed(self,g,uid):
        if not self.role_id:return self.store.active(g.id,uid)
        return not self.store.path.exists() or not self.store.query("SELECT 1 FROM blocked WHERE guild IN (0,?) AND member=?",g.id,uid)

    async def eligible(self,g,uid,rid):
        if not self.subscribed(g,uid):return None
        try:m=await g.fetch_member(uid)
        except discord.NotFound:
            self.store.change(g.id,uid,False)
            return None
        if m.bot or m.pending or (rid and not any(str(r.id)==rid for r in m.roles)):return None
        if self.role_id and not any(r.id==self.role_id and r.name.casefold()=="dmall" for r in m.roles):return None
        return m if self.subscribed(g,uid) else None

    async def work(self,g,rid,text,ids,sending):
        s=self.state
        targets=[]
        try:
            if not sending and self.role_id:
                ids=[m.id async for m in g.fetch_members(limit=None) if not m.bot and any(r.id==self.role_id for r in m.roles)]
                s["total"]=len(ids)
            for uid in ids:
                if time.monotonic()>self.dashboard.expiry or not self.bot.is_ready():
                    raise RuntimeError("Session interrompue.")
                m=await self.eligible(g,uid,rid)
                if m is None:s["skipped"]+=1
                elif sending:
                    if self.dashboard.readonly or time.monotonic()>self.dashboard.expiry:raise RuntimeError("Envoi suspendu.")
                    try:
                        await m.send("**"+discord.utils.escape_markdown(g.name)+"**\n"+text+
                            "\n\n-# Pour arrêter toutes les annonces de ce bot, réponds STOP.",
                            allowed_mentions=discord.AllowedMentions.none())
                        s["sent"]+=1
                    except discord.Forbidden:s["failed"]+=1
                    except discord.HTTPException as e:
                        raise RuntimeError("Envoi interrompu · Discord HTTP "+str(e.status)+" · "+str(e.code))
                    await asyncio.sleep(2)
                else:targets.append(uid)
                s["processed"]+=1
            if sending:s["phase"]="done"
            elif targets:
                self.plan=(time.monotonic()+300,g.id,rid,text,targets)
                s.update(phase="ready",token=secrets.token_urlsafe(24),count=len(targets))
            else:s["phase"]="empty"
        except asyncio.CancelledError:raise
        except Exception as e:
            s.update(phase="error",error=str(e) if isinstance(e,RuntimeError) else "Vérification interrompue · "+type(e).__name__)

    def start(self,g,rid,text,ids,sending):
        self.state=dict(phase="sending" if sending else "checking",total=len(ids),processed=0,sent=0,failed=0,skipped=0,
                        server=g.name,target=g.get_role(int(rid)).name if rid else "@everyone",text=text)
        self.task=asyncio.create_task(self.work(g,rid,text,ids,sending))
        return self.state

    async def run(self,op,a):
        if op=="status":return self.state
        if op=="stop":
            await self.stop()
            self.state["phase"]="stopped"
            return self.state
        if self.task and not self.task.done():raise RuntimeError("Une opération est déjà en cours.")
        if not self.bot.is_ready():raise RuntimeError("Bot déconnecté.")
        if op=="servers":
            return dict(bot=str(self.bot.user),servers=[dict(id=str(g.id),name=g.name) for g in self.bot.guilds if g.me and not g.unavailable])
        if op=="confirm":
            plan=self.plan
            if not plan or self.state["phase"]!="ready" or not secrets.compare_digest(a[0],self.state["token"]) or time.monotonic()>plan[0]:
                raise RuntimeError("Aperçu expiré ou déjà utilisé. Recommence la vérification.")
            self.plan=None
            _,gid,rid,text,targets=plan
            g=self.guild(gid)
            if rid and not g.get_role(int(rid)):raise RuntimeError("Rôle supprimé.")
            if await self.mode(g)!=self.role_id:raise RuntimeError("Configuration modifiée. Recommence la vérification.")
            return self.start(g,rid,text,targets,True)
        g=self.guild(a[0])
        if op=="details":
            role_id=await self.mode(g)
            self.chosen=(g.id,role_id)
            return dict(dmall=bool(role_id),count=len(self.store.members(g.id)),
                roles=[dict(id=str(r.id),name=r.name) for r in reversed(g.roles) if not r.is_default()],
                channels=[dict(id=str(c.id),name=c.name) for c in g.text_channels
                          if c.permissions_for(g.me).view_channel and c.permissions_for(g.me).send_messages])
        if op=="panel":
            c=g.get_channel(int(a[1]))
            if not isinstance(c,discord.TextChannel) or not c.permissions_for(g.me).send_messages or not c.permissions_for(g.me).view_channel:
                raise RuntimeError("Salon inaccessible.")
            await c.send("**Annonces du serveur en MP**\nAbonne-toi pour recevoir les actualités de ce serveur. "
                         "Le bot conserve ton identifiant pour cet abonnement. Tu peux te désabonner ici à tout moment quand le bot est connecté.",
                         view=SubscribePanel(self.store),allowed_mentions=discord.AllowedMentions.none())
            return True
        if op=="preview":
            _,rid,text=a
            if not 1<=len(text.strip())<=1600:raise RuntimeError("Message attendu · 1 à 1 600 caractères.")
            if rid and (not g.get_role(int(rid)) or int(rid)==g.id):raise RuntimeError("Rôle introuvable.")
            self.plan=None
            self.role_id=await self.mode(g)
            if getattr(self,"chosen",(g.id,self.role_id))!=(g.id,self.role_id):raise RuntimeError("Configuration modifiée. Sélectionne à nouveau le serveur.")
            return self.start(g,rid,text.strip(),[] if self.role_id else self.store.members(g.id),False)
        raise ValueError()
