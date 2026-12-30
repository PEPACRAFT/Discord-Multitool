"""Tests locaux sans compte Discord. Exécuter depuis la racine."""
import sys, asyncio, json, aiohttp, discord
from pathlib import Path
from unittest.mock import Mock, AsyncMock
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from Sources.bot_bridge import Dashboard, ext

async def test():
    client=ext["LiveClient"](intents=discord.Intents.default())
    await client._async_setup_hook()
    channel=Mock(spec=discord.DMChannel,id=123,guild=None,send=AsyncMock())
    message=discord.Message(state=client._connection,channel=channel,data=dict(
        id="123456789012345678",author=dict(id="234567890123456789",username="test",avatar=None,discriminator="0"),
        type=0,content="test",attachments=[],embeds=[],mentions=[],mention_roles=[]))
    assert json.loads(json.dumps(ext["message_info"](message)))["authorId"]=="234567890123456789"
    client.dispatch("message",message)
    assert client.events[-1][3]=="123"
    bot=Mock()
    bot.get_channel.return_value=channel
    d=Dashboard(Mock(bot=bot,inbox={"123":{}}))
    url=await d.start()
    try:
        async with aiohttp.ClientSession() as c:
            async def call(op,*args):
                async with c.post(url.split("#")[0]+"api",headers={"Origin":"http://"+d.host,"X-Session":d.key},
                                  json=dict(op=op,args=args)) as resp:return await resp.json()
            assert "data" in await call("publish","123","texte","","","a.txt:YWJj","b.txt:ZA==")
            files=channel.send.call_args.kwargs["files"]
            assert [f.fp.read() for f in files]==[b"abc",b"d"]
            assert "data" in await call("publish","123","","",json.dumps({"title":"Test"}))
            assert channel.send.call_args.kwargs["embed"].title=="Test"
            assert "error" in await call("publish","123","","","")
            assert "error" in await call("publish","123","abc","","","../bad:YWJj")
            assert (await call("readonly","1"))["data"]
            assert "error" in await call("publish","123","non","","")
            assert channel.send.await_count==2
            assert not (await call("readonly","0"))["data"]
            assert "data" in await call("send_poll","123","Question","24","0","Oui","Non")
            assert len(channel.send.call_args.kwargs["poll"].answers)==2
            assert "error" in await call("send_poll","123","Question","24","0","Oui")
            assert "texte" not in str(d.audit)
    finally:
        await d.runner.cleanup()
        await client.close()
    print("OK dashboard")
if __name__=="__main__":asyncio.run(test())
