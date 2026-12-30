import sys,asyncio,os;sys.path.insert(0,os.getcwd())
if len(sys.argv)>1:sys.path.insert(0,sys.argv[1])
from playwright.async_api import async_playwright,expect
from Sources.bot_bridge import Dashboard
import aiohttp
class Dummy(Dashboard):
 async def run(self,op,args):
  self.calls.append((op,args))
  if op=="embed_emojis":return [dict(name="wave",code="<:wave:123456789012345678>",url="")]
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
   await page.route("https://cdn.discordapp.com/**",lambda r:r.abort())
   await page.get_by_text("Embed",exact=True).click()
   await page.fill('[aria-label="Titre"]',"Annonce")
   await page.fill('[aria-label="Description"]',"Ligne 1\nLigne 2")
   await page.locator("summary").filter(has_text="Émojis").click()
   await page.click('[title="wave"]')
   await page.locator("summary").filter(has_text="Champs").click()
   await page.get_by_text("+ Champ",exact=True).click()
   await page.fill('[aria-label="Nom du champ 1"]',"Un champ")
   await page.fill('[aria-label="Valeur"]',"Valeur du champ")
   await page.locator("summary").filter(has_text="Boutons").click()
   await page.get_by_text("+ Bouton",exact=True).click()
   await page.fill('[aria-label="Libellé"]',"Ouvrir")
   await page.fill('[aria-label="URL du bouton"]',"https://example.org")
   await page.get_by_text("+ Bouton",exact=True).click()
   await page.locator('.studio select').last.select_option('success')
   await page.locator('[aria-label="Libellé"]').last.fill('Infos')
   await page.fill('[aria-label="Réponse privée"]',"bonjour")
   assert await page.locator(".studioRight .embedField").count()==1
   assert await page.locator(".studioRight .emoji").count()==1
   await page.click("#ok")
   await page.wait_for_selector("#ok",state="hidden")
   import json
   from Sources.dashboard_tools import embed_payload
   data=json.loads(next(a[3] for op,a in d.calls if op=="publish"))
   payload=embed_payload(data)
   assert payload["embed"].description=="Ligne 1\nLigne 2<:wave:123456789012345678>"
   assert len(payload["view"].children)==2
   from unittest.mock import AsyncMock
   interaction=AsyncMock()
   await payload["view"].children[1].callback(interaction)
   assert interaction.response.send_message.call_args.args[0]=="bonjour"
   assert not errors,errors
   await browser.close()
   print("OK Edge")
 finally:await d.runner.cleanup()
asyncio.run(test())
