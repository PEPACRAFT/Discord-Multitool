import sys,asyncio,os;sys.path.insert(0,os.getcwd())
if len(sys.argv)>1:sys.path.insert(0,sys.argv[1])
from playwright.async_api import async_playwright
from Sources.bot_bridge import Dashboard
import aiohttp
class Dummy(Dashboard):
 async def run(self,op,args):
  if op=="preferences":return {}
  if op=="profile_plus":return dict(flags=[],created="2020",banner="")
  if op=="home":return dict(name="Nexus",avatar="",guilds=[dict(id="1",name="Studio",icon="")])
  if op=="channels":return [dict(name="général",kind="text",id="2",topic="Bienvenue",group="Communauté")]
  if op=="history":return [dict(id="3",mine=True,name="Nexus",avatar="",bot=True,time="2026-01-01T10:00:00Z",text="Bonjour <script>",reply="",files=[],embeds=[],reactions=[])]
  print(op,args)
  return ["OK"]
async def test():
 d=Dummy(None);url=await d.start()
 try:
  async with aiohttp.ClientSession() as c:
   async with c.post(url.split("#")[0]+"api",json={}) as r:assert r.status==403
  async with async_playwright() as p:
   browser=await p.chromium.launch(channel="msedge",headless=True)
   page=await browser.new_page()
   page.set_default_timeout(4000)
   page.on('pageerror',lambda e: print("ERROR",e))
   await page.goto(url)
   await page.locator("article").hover()
   await page.get_by_text("Répondre").click()
   await page.fill("#draft","test")
   await page.click("#send")
   await page.locator("article").hover()
   await page.get_by_text("Réagir").click()
   await page.click("#ok")
   await page.wait_for_selector("#ok",state="hidden")
   await page.click("#close")
   await page.locator("article").hover()
   await page.get_by_text("Modifier").click()
   await page.fill("#draft","texte corrigé")
   await page.click("#send")
   await page.locator("article").hover()
   await page.get_by_text("Supprimer").click()
   await page.click("#ok")
   await page.wait_for_selector("#ok",state="hidden")
   await page.click("#close")
   await page.click("#actions")
   await page.click("#ok")
   await page.click("#close")
   await page.set_viewport_size(dict(width=390,height=840))
   await page.click("#toggle")
   await page.click("#channels button")
   print("OK browser")
   await browser.close()
 finally:await d.runner.cleanup()
asyncio.run(test())


