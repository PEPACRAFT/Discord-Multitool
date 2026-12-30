import sys,asyncio,os;sys.path.insert(0,os.getcwd())
if len(sys.argv)>1:sys.path.insert(0,sys.argv[1])
from playwright.async_api import async_playwright,expect
from Sources.bot_bridge import Dashboard
import aiohttp
class Dummy(Dashboard):
 async def run(self,op,args):
  self.calls.append((op,args))
  if op=="preferences":return {}
  if op=="home":return dict(name="Nexus",avatar="",guilds=[dict(id="1",name="Studio",icon="")])
  if op=="channels":return [dict(name="général",kind="text",id="2",topic="Bienvenue",group="Communauté")]
  if op=="history":return [dict(id="3",mine=True,name="Nexus",avatar="",bot=True,time="2026-01-01T10:00:00Z",text="**Bonjour** <script> ||secret||",reply="",files=[],embeds=[],reactions=[])]
  if op=="dm_list":return [dict(id="55",name="Alicia",uid="777",avatar="")]
  if op=="dm_history":return await self.run("history",[])
  if op=="pulse":return dict(seq=1,events=[],readonly=False)
  return ["OK"]
async def test():
 d=Dummy(None);d.calls=[];url=await d.start()
 try:
  async with aiohttp.ClientSession() as c:
   async with c.post(url.split("#")[0]+"api",json={}) as r:assert r.status==403
  async with async_playwright() as p:
   browser=await p.chromium.launch(channel="msedge",headless=True)
   page=await browser.new_page()
   page.set_default_timeout(4000)
   errors=[]
   page.on("pageerror",lambda e:errors.append(str(e)))
   await page.goto(url)
   await page.locator("article").first.wait_for()
   assert await page.locator("article script").count()==0
   assert "Bonjour" in await page.locator("article strong,article b").all_text_contents()
   await page.get_by_text("Sondage",exact=True).click()
   await page.fill("#modal input:not([type=checkbox])","Question")
   await page.fill("#modal textarea","Oui\nNon")
   await page.click("#ok")
   await page.wait_for_selector("#ok",state="hidden")
   assert ("send_poll",["2","Question","24","0","Oui","Non"]) in d.calls,d.calls
   await page.click("#close")
   await page.click("#inbox")
   await page.click(".contact")
   await page.wait_for_selector("#draft:enabled")
   await page.fill("#draft","test")
   await page.evaluate("queueFiles([new File(['abc'],'a.txt')])")
   await page.click("#send")
   await expect(page.locator("#draft")).to_have_value("")
   assert ("publish",["55","test","","","a.txt:YWJj"]) in d.calls,d.calls
   await page.keyboard.press("Control+k")
   await page.wait_for_selector("#modal[open]")
   await page.keyboard.press("Escape")
   assert not errors,errors
   await browser.close()
   print("OK Edge")
 finally:await d.runner.cleanup()
asyncio.run(test())
