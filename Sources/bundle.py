"""Construit le pont autonome pour le format historique des mises à jour signées."""
from pathlib import Path
import base64

def build():
    def source(name):
        return Path(__file__).with_name(name).read_text("utf-8-sig")
    bridge=source("bot_bridge.py")
    marker='ext=runpy.run_path(str(Path(__file__).with_name("dashboard_tools.py")))'
    page_line=next(line for line in bridge.splitlines() if "page=(root/" in line)
    if bridge.count(marker)!=1:raise ValueError("Point d’insertion introuvable")
    page=source("interface.html").replace("/* DASHBOARD_JS */",source("dashboard.js"))
    helper=source("dashboard_tools.py")
    mail_marker='mailmod=runpy.run_path(str(Path(__file__).with_name("announcements.py")))'
    mail_line=next(line for line in bridge.splitlines() if 'if self.mail:page=' in line)
    bridge=bridge.replace(mail_line,"        if self.mail:page="+repr(source("announcements.html")))
    bridge=bridge.replace(mail_marker,source("announcements.py")+"\nmailmod=globals().copy()")
    bridge=bridge.replace(page_line,"        page="+repr(page)).replace(marker,helper+"\next=globals().copy()")
    compile(bridge,"bot_bridge.py","exec")
    return bridge.encode("utf8")

if __name__=="__main__":
    print(base64.b64encode(build()).decode("ascii"))
