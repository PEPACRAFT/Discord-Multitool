"""Build the offline Windows installer from the current release and its locked environment."""
from pathlib import Path
import tempfile,sys,zipfile,subprocess,os,re
root=Path(__file__).resolve().parents[1]
os.chdir(root)
base=Path(sys.base_prefix)
site=Path(sys.prefix)/'Lib/site-packages'
assert sys.prefix!=sys.base_prefix and sys.version_info[:2]==(3,15)
out=root/'Partage'/'Setup-04052010-2.13.0.exe'
out.parent.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory() as work:
    package=Path(work)/'app.zip'
    with zipfile.ZipFile(package,'w',zipfile.ZIP_DEFLATED,compresslevel=5) as z:
        def add(f,name):
            assert f.is_file() and not f.is_symlink(),f
            z.write(f,str(name).replace(chr(92),'/'))
        for f in ('Pseudo.exe Configuration/Guide-bot.txt Images/rouge.ico Images/discord.svg Dictionnaires/words-fr.tsv Dictionnaires/words-en.tsv Dictionnaires/adj-fr.tsv Dictionnaires/adj-en.tsv Licences/LICENCE-WordNet.txt Licences/LICENCE-discord.py.txt Licences/LICENCE-icone.txt Licences/SOURCES-dictionnaires.txt').split():
            add(Path(f),f)
        for f in 'announcements.html announcements.py bot_bridge.py dashboard_tools.py dashboard.js interface.html requirements.txt'.split():
            add(Path('Sources')/f,'Sources/'+f)
        runtime='.venv/Scripts/'
        for f in 'abi3t-compat/python3t.dll python.exe python315.dll python3.dll vcruntime140.dll vcruntime140_1.dll LICENSE.txt'.split():
            add(base/f,runtime+f)
        z.writestr(runtime+'python315._pth','.\nLib\nLib/site-packages\n')
        for f in (base/'DLLs').iterdir():
            if f.suffix in ('.pyd','.dll') and not f.name.startswith(('_test','_tkinter','tcl')):add(f,runtime+f.name)
        for f in (base/'Lib').rglob('*.py'):
            rel=f.relative_to(base/'Lib')
            if rel.parts[0] not in ('site-packages','test','idlelib','tkinter','turtledemo','venv','ensurepip') and f.name not in ('sitecustomize.py','usercustomize.py'):
                add(f,runtime+'Lib/'+rel.as_posix())
        modules=set('aiohappyeyeballs aiohttp aiosignal attr attrs audioop certifi cffi charset_normalizer davey discord frozenlist idna multidict nacl PIL propcache pycparser requests urllib3 yarl _cffi_backend.cp315-win_amd64.pyd'.split())
        for line in Path('Sources/requirements.txt').read_text('utf-8-sig').splitlines():
            if line.strip():
                name,ver=line.split('==')
                modules.add(re.sub('[-.]','_',name)+'-'+ver+'.dist-info')
        for name in sorted(modules):
            folder=site/name
            assert folder.exists(),folder
            for f in ([folder] if folder.is_file() else folder.rglob('*')):
                if not f.is_file() or '__pycache__' in f.parts or f.name in ('RECORD','direct_url.json') or f.suffix in ('.pyc','.pyo'):continue
                add(f,runtime+'Lib/site-packages/'+f.relative_to(site).as_posix())
    exe=Path(work)/out.name
    subprocess.run([os.environ['WINDIR']+'/Microsoft.NET/Framework64/v4.0.30319/csc.exe','/nologo','/target:winexe','/platform:x64','/out:'+str(exe),'/resource:'+str(package)+',app.zip',r'/win32icon:Images\rouge.ico','/r:System.IO.Compression.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll',r'Installation\Setup.cs'],check=True)
    subprocess.run([exe,'--verify'],check=True,timeout=100)
    exe.replace(out)
    print(out,out.stat().st_size)


