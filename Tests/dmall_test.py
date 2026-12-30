import asyncio,tempfile,time,sys,os
from types import SimpleNamespace as N
from unittest.mock import AsyncMock
sys.path.insert(0,os.getcwd())
from Sources.announcements import Campaign,Subscriptions
async def check(root):
    role=N(id=10,name='dmall',managed=False,is_default=lambda:False)
    extra=N(id=20,name='Art',is_default=lambda:False)
    members=[N(id=i,roles=r,bot=False,pending=False,send=AsyncMock()) for i,r in enumerate([[role],[role,extra],[extra],[role,extra]])]
    async def stream(limit):
        for m in members:yield m
    option=N(title='Recevoir les annonces en MP',role_ids={10})
    config=N(enabled=True,prompts=[N(options=[option],required=False,in_onboarding=True)])
    g=N(id=111,name='Test',me=True,unavailable=False,roles=[role,extra],get_role=lambda i:extra,text_channels=[],onboarding=AsyncMock(return_value=config),fetch_members=stream,fetch_member=AsyncMock(side_effect=lambda i:members[i]))
    b=N(get_guild=lambda i:g,is_ready=lambda:True,intents=N(members=True))
    store=Subscriptions(1,root)
    c=Campaign(N(session=N(bot=b),expiry=time.monotonic()+300,readonly=False),store)
    assert (await c.run('details',['111']))['dmall']
    await c.run('preview',['111','','test']);await c.task
    assert c.state['count']==3
    await c.run('preview',['111','20','test']);await c.task
    assert c.state['count']==2
    members[1].roles=[extra]
    store.query("INSERT INTO blocked VALUES (0,3)")
    await c.run('confirm',[c.state['token']]);await c.task
    assert c.state['skipped']==2 and all(not m.send.called for m in members)
    g.roles.append(role)
    try:await c.mode(g)
    except RuntimeError:pass
    else:raise AssertionError()
    print('OK dmall')
with tempfile.TemporaryDirectory() as root:asyncio.run(check(root))
