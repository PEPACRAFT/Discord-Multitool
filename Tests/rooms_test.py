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
  if op=="channels":return [dict(name="général",kind="text",id="2",topic="Bienvenue",group="Communauté"),dict(name="Studio vocal",id="5",group="Communauté",topic="",kind="voice",canJoin=True)]
  if op=="history":return [dict(uid="123456789012345678",color="#ff8566",id="3",mine=True,name="Nexus",avatar="",bot=True,time="2026-01-01T10:00:00Z",text="Bonjour <script>",reply="",files=[],embeds=[],reactions=[])]
  if op=="member":return dict(name="Lea",display="Léa",id=args[1],avatar="",nick="Léa",roles=[dict(id="7",color="#cc99ff",name="Artiste",edit=True)],available=[dict(id="8",name="Créateur",flags=[])],canBan=True,canNick=True,canMute=True,created="2020-03-16",joined="2022-05-04")
  if op=="guild_profile":return dict(id="1",name="Studio",icon="",roles=5,permissions=["manage_guild"],canEdit=False,highest="Test",created="2020",count=4)
  if op=="bot_profile":return dict(name="Nexus",id="2",avatar="",banner="")
  if op=="guild_roles":return dict(create=True,roles=[dict(name="Artiste",id="7",color="#aa4422",edit=True,flags=["send_messages"])],flags=["send_messages"])
  if op=="invites":return dict(manage=True,create=["2"],links=[dict(code="abc",url="https://discord.gg/abc",channel="général",uses=1,maximum=5,author="Test")])
  if op=="community":return dict(enabled=True,admin=True,edit=True,rules="2",updates="2",description="Test")
  if op=="voice_connect":return dict(id="5",name="Studio vocal",guild="Studio")
  if op=="voice_status":return None
  if op=="room_info":return dict(name="général",kind="text",edit=True,topics=True,topic="Bienvenue",slow=0,nsfw=False,news=False,archive=1440,categories=[],category="")
  if op=="room_roles":return [dict(id="1",name="@everyone")]
  if op=="room_perms":return dict(name="@everyone",values=dict(view_channel=None,send_messages=True),allowed=["view_channel"])
  if op=="room_hooks":return []
  if op=="room_invites":return dict(create=["2"],manage=True,links=[])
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
   await page.fill("#draft","mon brouillon")
   await page.click(".voiceLine button:last-child")
   await page.click("#channels .roomRow button:first-child")
   assert await page.input_value("#draft")=="mon brouillon"
   await page.click("article .body",button="right")
   await page.wait_for_selector(".popup button")
   await page.keyboard.press("Escape")
   await page.click(".voiceLine button:first-child")
   await page.wait_for_selector("#voiceDock b")
   await page.click("#voiceDock button")
   await page.click("article .who")
   await page.click("#addRole")
   await page.click(".roleMenu button")
   await page.wait_for_selector("#profile:not(.busy) .chip button")
   await page.click(".chip button")
   await page.wait_for_selector("#profile:not(.busy) #addRole")
   await page.click("#closeProfile")
   await page.click("#serverSettings")
   await page.click(".settingsTabs button:text('Rôles')")
   await page.click(".roleList button")
   await page.wait_for_selector(".actionsBar")
   await page.click(".settingsTabs button:text('Communauté')")
   await page.wait_for_selector(".settingsPane select")
   await page.click(".settingsTabs button:text('Invitations')")
   await page.wait_for_selector(".inviteLink")
   await page.wait_for_timeout(250)
   await page.click(".settingsPane .primary")
   await page.wait_for_selector("#profileMsg:text('créée')")
   await page.click("#closeProfile")
   await page.click("#server")
   await page.wait_for_selector(".popup button")
   await page.keyboard.press("Escape")
   await page.locator(".gear").first.click()
   await page.wait_for_selector(".topicbar")
   await page.wait_for_timeout(250)
   await page.fill(".settingsPane textarea","Nouveau sujet")
   page.on("dialog",lambda x: asyncio.create_task(x.accept()))
   await page.click(".actionsBar .primary")
   await page.wait_for_selector("#profile:not(.busy) .topicbar")
   await page.locator(".settingsTabs button").filter(has_text="Permissions").click()
   await page.click(".settingsPane .primary")
   await page.click(".tri .no:enabled")
   await page.click(".actionsBar .primary")
   await page.locator(".settingsTabs button").filter(has_text="Intégrations").click()
   await page.wait_for_selector("text=Aucun webhook")
   print("OK new UI")
   await browser.close()
 finally:await d.runner.cleanup()
asyncio.run(test())



