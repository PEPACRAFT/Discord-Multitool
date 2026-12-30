import sys,os
sys.path.insert(0,os.getcwd())
import asyncio,discord
from unittest.mock import Mock,AsyncMock
from Sources.bot_bridge import Dashboard
async def run():
 b=Mock(); b.user.id=1;g=Mock(features=["COMMUNITY"],bitrate_limit=96000,categories=[])
 b.get_guild.return_value=g
 m=Mock(guild_permissions=discord.Permissions.all())
 g.fetch_member=AsyncMock(return_value=m)
 c=Mock(spec=discord.TextChannel,name="general",category_id=None,slowmode_delay=0,topic="abc",nsfw=False,default_auto_archive_duration=1440)
 c.name="general"
 c.permissions_for.return_value=m.guild_permissions
 c.is_news.return_value=False
 g.get_channel_or_thread.return_value=c
 c.overwrites_for.return_value=discord.PermissionOverwrite(speak=False,send_messages=True)
 d=Dashboard(Mock(bot=b))
 async def call(op,*args):return await d.run("room_"+op,["1","2",*args])
 print(await call("info"))
 await call("apply","role","12",'{"view_channel":false,"send_messages":null}')
 ow=c.set_permissions.call_args.kwargs['overwrite']
 assert ow.speak is False and ow.view_channel is False and ow.send_messages is None
 await call("edit",'{"slow":5,"topic":"abc"}')
 assert c.edit.call_args.kwargs["slowmode_delay"]==5
 c.permissions_for.return_value=discord.Permissions(view_channel=True)
 for op,args in [('apply',['role','12','{"view_channel":true}']),('edit',['{"name":"new"}']),('delete',['general'])]:
  try:await call(op,*args)
  except RuntimeError:continue
  assert False,op
 print("OK")
asyncio.run(run())
