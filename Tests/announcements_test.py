"""Local only. Fake guild, real request validation, SQLite and Edge."""
import asyncio, os, sys, tempfile
from types import SimpleNamespace as NS
from unittest.mock import AsyncMock
sys.path.insert(0,os.getcwd())
if len(sys.argv)>1:sys.path.insert(0,sys.argv[1])
from playwright.async_api import async_playwright
from Sources.bot_bridge import Dashboard,mailmod

async def test(root):
    role=NS(id=55,name="Artistes",is_default=lambda:False)
    users={i:NS(id=i,bot=False,pending=False,roles=[role] if i!=4 else [],send=AsyncMock()) for i in [3,4,5,6]}
    guild=NS(id=11,name="Studio",me=True,unavailable=False,text_channels=[],roles=[role],
             get_role=lambda i:role if i==55 else None,fetch_member=AsyncMock(side_effect=users.get))
    bot=NS(user="Nexus",guilds=[guild],get_guild=lambda i:guild if i==11 else None,is_ready=lambda:True)
    d=Dashboard(NS(bot=bot))
    store=mailmod["Subscriptions"](77,root)
    view=mailmod["SubscribePanel"](store)
    assert view.is_persistent()
    interaction=NS(guild_id=11,user=users[3],response=NS(send_message=AsyncMock()))
    await view.children[0].callback(interaction)
    await view.children[0].callback(interaction)
    assert store.members(11)==[3]
    await view.children[1].callback(interaction)
    assert store.members(11)==[]
    for i in [3,4,5]:store.change(11,i,True)
    assert not mailmod["Subscriptions"](78,root).members(11)
    d.mail=mailmod["Campaign"](d,store)
    await d.mail.run("preview",["11","","Salut"])
    await d.mail.task
    assert d.mail.state["count"]==3
    await d.mail.stop()
    d.mail.state={"phase":"idle"}
    url=await d.start()
    try:
        async with async_playwright() as pw:
            browser=await pw.chromium.launch(channel="msedge",headless=True)
            page=await browser.new_page()
            page.set_default_timeout(10000)
            errors=[]
            page.on("pageerror",lambda e:errors.append(str(e)))
            await page.goto(url)
            await page.locator("#list button").click()
            await page.get_by_text("Un rôle",exact=True).click()
            await page.locator("#list button").click()
            await page.fill("textarea","Salut")
            await page.locator("footer .primary").click()
            confirm=page.get_by_text("Confirmer et envoyer 2 MP")
            await confirm.wait_for()
            token=d.mail.state["token"]
            assert all(not m.send.called for m in users.values())
            store.change(11,5,False)
            await confirm.click()
            await page.get_by_text("Envoi terminé").wait_for()
            assert d.mail.state["sent"]==1 and d.mail.state["skipped"]==1
            assert users[3].send.await_count==1 and not any(users[i].send.called for i in [4,5,6])
            try:await d.mail.run("confirm",[token])
            except RuntimeError:pass
            else:raise AssertionError("Replayed token")
            assert not errors,errors
            await browser.close()
    finally:
        await d.runner.cleanup()
        await d.mail.stop()
    print("OK DM All")

with tempfile.TemporaryDirectory() as root:asyncio.run(test(root))
