import sys,os
sys.path.insert(0,os.getcwd())
import asyncio,discord
from unittest.mock import AsyncMock,Mock
from Sources.bot_bridge import Dashboard
async def test():
 bot=Mock();bot.user.id=1;bot.voice_clients=[]
 g=Mock(owner_id=99,voice_client=None,edit=AsyncMock(),features=[])
 bot.get_guild.return_value=g
 me=Mock(id=1,top_role=10,guild_permissions=discord.Permissions.none())
 m=Mock(id=2,top_role=5,bot=False,guild_permissions=discord.Permissions.none(),add_roles=AsyncMock(),remove_roles=AsyncMock())
 r=Mock(managed=False);r.is_default.return_value=False;r.__lt__=lambda self,x:True
 g.get_role.return_value=r
 g.fetch_member=AsyncMock(side_effect=lambda i:me if i==1 else m)
 d=Dashboard(Mock(bot=bot))
 async def deny(op,args):
  try:await d.run(op,args)
  except RuntimeError:return
  raise AssertionError(op)
 a=["10","2","3","add"]
 await deny("member_role",a)
 me.guild_permissions=discord.Permissions.all()
 m.top_role=11
 await deny("member_role",a)
 m.top_role=5;r.managed=True
 await deny("member_role",a)
 r.managed=False
 await d.run("member_role",a)
 await d.run("member_role",a[:-1]+["remove"])
 m.add_roles.assert_awaited_once();m.remove_roles.assert_awaited_once()
 c=Mock(spec=discord.VoiceChannel,id=6);c.name="Vocal";c.connect=AsyncMock()
 g.get_channel.return_value=c
 await d.run("voice_connect",["10","6"])
 c.connect.assert_awaited_once_with(timeout=20,reconnect=False,self_deaf=True,self_mute=True)
 t=Mock(spec=discord.TextChannel);t.create_invite=AsyncMock()
 g.get_channel.return_value=t
 await d.run("invite_create",["10","4","3600","1"])
 t.create_invite.assert_awaited_once()
 g.verification_level=discord.VerificationLevel.none
 await d.run("community_save",["10","1","4","5",""])
 assert g.edit.call_args.kwargs["community"]
 me.guild_permissions=discord.Permissions.none()
 await deny("community_save",["10","1","4","5",""])
 print("OK server permissions")
asyncio.run(test())
