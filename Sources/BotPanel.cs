using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Color=System.ConsoleColor;

partial class Scout {
    bool confirmBot;
    string sessionName="",op="";
    string[] questions=new string[0];
    List<string> argsBot=new List<string>();
    Process bridge;
    Task<Reply> pending;
    class Reply {public bool ok{get;set;}public string[] lines{get;set;}}
    string[] ExtraNames(){return english?
        new[]{"Webhooks","Sender","Server info","User info","React","Voice","Nickname","Activities","Clean up","About","Updates"}:
        new[]{"Webhooks","Envoi","Serveur","Utilisateur","Réaction","Vocal","Surnom","Activités","Nettoyage","À propos","Mises à jour"};}
    string ExtraTitle(){if(tool>=28)return SecurityTitle();return (english?"WEBHOOKS SENDER SERVER USER REACTION VOICE NICKNAME ACTIVITY CLEANUP ABOUT UPDATE":"WEBHOOKS ENVOI SERVEUR PROFIL REACTION VOCAL SURNOM ACTIVITES NETTOYAGE CREDITS MAJ").Split(' ')[tool-17];}
    static readonly string appDir=AppDomain.CurrentDomain.BaseDirectory;
    Reply CallBot(string action,string[] values){
        try{
            if(bridge==null||bridge.HasExited){
                var info=new ProcessStartInfo(Path.Combine(appDir,@".venv\Scripts\python.exe"),"-I -B -u Sources\\bot_bridge.py"){
                    WorkingDirectory=appDir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,
                    RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
                bridge=Process.Start(info);bridge.BeginErrorReadLine();
            }
            var json=new JavaScriptSerializer();
            byte[] line=Encoding.UTF8.GetBytes(json.Serialize(new{op=action,args=values,en=english})+"\n");
            bridge.StandardInput.BaseStream.Write(line,0,line.Length);bridge.StandardInput.BaseStream.Flush();
            Array.Clear(line,0,line.Length);
            var msg=bridge.StandardOutput.ReadLine();
            if(msg!=null)return json.Deserialize<Reply>(msg);
        }catch(Exception){}
        return new Reply{ok=false,lines=new[]{L("Module du bot indisponible. Vérifie .venv et Sources.","Bot module unavailable. Check .venv and Sources.")}};
    }
    void StopBridge(){
        if(bridge==null)return;
        try{bridge.StandardInput.Close();bridge.WaitForExit(3000);}catch(Exception){}
        bridge.Dispose();
    }
    void SetupExtra(){
        confirmBot=false;argsBot.Clear();op="";questions=new string[0];buffer="";
        if(tool==29||tool==32)ResetLocalSecurity();
        if(tool>=25&&tool<=27)SystemPage();
    }
    string[] Actions(){
        switch(tool){
        case 28:return new[]{L("Voir mon profil côté bot","View my bot-visible profile")};
        case 30:return new[]{L("Examiner un webhook du bot","Inspect a bot-owned webhook")};
        case 31:return new[]{L("Auditer mon serveur","Audit my server")};
        case 17:return L("Lister|Créer|Tester sans envoi|Renommer|Supprimer","List|Create|Read-only test|Rename|Delete").Split('|');
        case 18:return new[]{L("Composer un message","Compose message")};
        case 19:return L("Infos par ID|Mes serveurs","By ID|My servers").Split('|');
        case 20:return new[]{L("Voir le profil public par ID","Public profile by ID")};
        case 21:return new[]{L("Ajouter une réaction","Add one reaction")};
        case 22:return L("Rejoindre en sourdine|Quitter le vocal","Join muted|Leave voice").Split('|');
        case 23:return new[]{L("Modifier le surnom du bot","Change bot nickname")};
        default:return L("Démarrer la rotation|Arrêter la rotation","Start rotation|Stop rotation").Split('|');
        }
    }
    void ConfigureAction(string action){
        pickedLabel="";targets=null;op=action;argsBot.Clear();preview.Clear();noticeTool="";scroll=0;confirmBot=false;
        string ch=L("ID du salon","Channel ID"),hook=L("ID du webhook","Webhook ID"),name=L("Nom du webhook","Webhook name"),guild=L("ID du serveur","Server ID");
        switch(op){
        case "login":questions=new[]{L("Jeton du bot officiel · saisie masquée","Official bot token · hidden input")};break;
        case "create":questions=new[]{ch,name};break;
        case "rename":questions=new[]{hook,name};break;
        case "delete":case "test":questions=new[]{hook};break;
        case "hook_send":questions=new[]{L("Message via ","Message via ")+selectedHook};break;
        case "metadata":case "reply_msg":case "edit_msg":case "delete_msg":
            var target=new[]{L("ID du salon ou lien du message","Channel ID or message link"),L("ID du message","Message ID")};
            questions=(op=="delete_msg"||op=="metadata")?target:target.Concat(new[]{op=="reply_msg"?L("Réponse · Maj+Entrée : ligne","Reply · Shift+Enter: newline"):L("Nouveau texte · Maj+Entrée : ligne","New text · Shift+Enter: newline")}).ToArray();
            break;
        case "bot_send":questions=new[]{ch,L("Message · Maj+Entrée : ligne","Message · Shift+Enter: newline")};break;
        case "send":questions=new[]{hook,L("Message · Maj+Entrée : ligne","Message · Shift+Enter: newline")};break;
        case "role_info":questions=new[]{L("ID du rôle","Role ID")};break;
        case "invite_once":case "channel_info":case "list":case "join":questions=new[]{ch};break;
        case "self":questions=new[]{L("Ton identifiant Discord","Your Discord ID")};break;
        case "inspect":questions=new[]{hook};break;
        case "audit":case "server":questions=new[]{guild};break;
        case "cdn":questions=new[]{L("URL HTTPS du CDN Discord","Discord CDN HTTPS URL")};break;
        case "assets":questions=new[]{guild,L("Ressource","Asset")};break;
        case "avatar":case "banner":case "badges":case "user":questions=new[]{L("ID de la personne","User ID")};break;
        case "react":questions=new[]{ch,L("ID du message","Message ID"),L("Émoji, par exemple 👍","Emoji, e.g. 👍")};break;
        case "nick":questions=new[]{guild,L("Nouveau surnom · vide pour rétablir","Nickname · blank to reset")};break;
        case "rotate":questions=new[]{L("Activités séparées par |","Activities separated by |"),L("Intervalle en secondes (60 à 86400)","Seconds between changes (60 to 86400)")};break;
        default:questions=new string[0];break;
        }
        NextField();
    }
    void NextField(){
        buffer="";
        if(op=="assets"&&argsBot.Count==1){
            var guild=argsBot[0];picking=true;typing=false;
            pending=Task.Run(()=>CallBot("asset_list",new[]{guild}));return;
        }
        if(argsBot.Count<questions.Length){Edit(questions[argsBot.Count]);return;}
        typing=false;
        if(new[]{"reply_msg","edit_msg","delete_msg","invite_once","create","rename","delete","send","bot_send","hook_send","react","join","leave","nick","rotate","stop","logout","clean","install"}.Contains(op)){
            confirmBot=true;scroll=0;return;
        }
        RunAction();
    }
    void RunAction(){
        confirmBot=false;scroll=0;
        if(tool>=25&&tool<=27){RunSystem();return;}
        var values=argsBot.ToArray();string action=op;argsBot.Clear();
        if(action=="hook_send"){
            try{values=new[]{picked.Read(),values[0]};}
            catch{noticeTool=L("Profil inaccessible.","Profile unavailable.");return;}
        }
        pending=Task.Run(()=>CallBot(action,values));
    }
    void ExtraKey(ConsoleKeyInfo info){
        lastFrame=null;var k=info.Key;
        if(k==ConsoleKey.O&&OutputShortcut()){OpenOutputFolder();return;}
        if(pending!=null)return;
        if(Controlled()){
            if(TargetKey(k))return;
            if(k==ConsoleKey.S&&!typing&&HasImage()){
                pending=Task.Run(()=>CallBot("asset_save",new string[0]));return;
            }
            if(k==ConsoleKey.Escape){ReturnControl();return;}
            if(!typing&&!confirmBot&&k==ConsoleKey.B){ReturnControl();HubPanel(HubState.Pick);return;}
        }
        if(typing){
            if(k==ConsoleKey.Escape){typing=false;buffer="";argsBot.Clear();noticeTool="";return;}
            if(k==ConsoleKey.Enter){
                if((op=="metadata"||op.EndsWith("_msg"))&&argsBot.Count==0&&buffer.Contains("/")){
                    var match=System.Text.RegularExpressions.Regex.Match(buffer.Trim(),@"^https://(?:(?:canary|ptb)\.)?discord\.com/channels/[0-9]+/([0-9]+)/([0-9]+)/?$");
                    if(!match.Success){noticeTool=L("Lien Discord invalide","Invalid Discord link");return;}
                    argsBot.Add(match.Groups[1].Value);argsBot.Add(match.Groups[2].Value);NextField();return;
                }
                if((op.EndsWith("send")||op=="reply_msg"||op=="edit_msg")&&argsBot.Count==questions.Length-1&&(info.Modifiers&ConsoleModifiers.Shift)!=0){if(buffer.Length<2000)buffer+="\n";return;}
                if(buffer.Trim()=="" && op!="login" && !(op=="nick"&&argsBot.Count==1))return;
                argsBot.Add(buffer.Trim());NextField();return;
            }
            if(k==ConsoleKey.Backspace && buffer.Length>0)buffer=buffer.Substring(0,buffer.Length-1);
            else if(k==ConsoleKey.Delete)buffer="";
            else if(k==ConsoleKey.V && (info.Modifiers&ConsoleModifiers.Control)!=0){
                try{buffer+=System.Windows.Forms.Clipboard.GetText().Replace("\r","");}catch(Exception){}
            }else if(!char.IsControl(info.KeyChar))buffer+=info.KeyChar;
            if(buffer.Length>2000){buffer="";noticeTool=L("Limite de 2 000 caractères","2,000 character limit");}
            return;
        }
        k=Direction(k);
        if(k==ConsoleKey.Escape){
            if(confirmBot){confirmBot=false;scroll=0;argsBot.Clear();return;}
            if(hubReturn!=0){
                tool=33;width=0;hubReturn=0;
                HubPanel(hookList||sessionName==""?HubState.Pick:HubState.Actions);return;
            }
            Navigate(0,0);return;
        }
        if(k==QuitShortcut){quit=true;return;}
        if(tool==29||tool==32){LocalSecurityKey(k);return;}
        if(k==ConsoleKey.UpArrow||k==ConsoleKey.PageUp){scroll=Math.Max(0,scroll-1);return;}
        if(k==ConsoleKey.DownArrow||k==ConsoleKey.PageDown){scroll++;return;}
        if(confirmBot){if(k==ConsoleKey.Y)RunAction();return;}
        int n=(int)k-(int)ConsoleKey.D1;
        if(n<0||n>8)n=(int)k-(int)ConsoleKey.NumPad1;
        if(tool>=25&&tool<=27){SystemKey(n);return;}
        if(Controlled()){
            if(k==ConsoleKey.C&&(op=="bot_link"||op=="invite_once")&&preview.Count>0&&preview[0].StartsWith("https://")){
                try{System.Windows.Forms.Clipboard.SetText(preview[0]);noticeTool=L("Lien copié","Link copied");}catch{noticeTool=L("Copie impossible","Copy failed");}
                return;
            }
            if(n==0&&botGroup>=0&&sessionName!="")ConfigureAction(botCommands[botGroup].Split(' ')[botItem]);
            return;
        }
        if(tool==18&&hubReturn!=0){
            if(n==0)ConfigureAction(hubReturn==Bots?"bot_send":hookList?"hook_send":"send");
            return;
        }
        if(k==ConsoleKey.B){ConfigureAction(sessionName==""?"login":"logout");return;}
        if(k==ConsoleKey.I){ConfigureAction("state");return;}
        string[] actions=tool>=28?new[]{tool==28?"self":tool==30?"inspect":"audit"}:new[]{"list create test rename delete","send","server servers","user","react","join leave","nick","rotate stop"}[tool-17].Split(' ');
        if(n>=0 && n<actions.Length){
            if(sessionName==""){noticeTool=L("Appuie sur B pour connecter ton bot.","Press B to connect your bot.");return;}
            ConfigureAction(actions[n]);
        }
    }
    void PageLines(IEnumerable<string> source){
        var lines=new List<string>();
        foreach(string value in source)foreach(string raw in value.Split('\n')){
            string s=Safe(raw);
            for(int i=0;i<Math.Max(1,s.Length);i+=width-1)lines.Add(s.Substring(i,Math.Min(width-1,s.Length-i)));
        }
        int n=Math.Max(1,height-row-1);
        scroll=Math.Max(0,Math.Min(scroll,lines.Count-n));
        foreach(string s in lines.Skip(scroll).Take(n))Line(Color.White,s);
        if(lines.Count>n)Line(Color.Yellow,Keys+"   "+(scroll+1)+"–"+(scroll+n)+" / "+lines.Count);
    }
    void ExtraDraw(){
        if(pending!=null && pending.IsCompleted){
            try{
                var reply=pending.GetAwaiter().GetResult();
                preview=reply.lines.ToList();noticeTool=reply.ok||op=="scan"?"":L("Opération non confirmée","Operation not confirmed");
                if(picking){
                    picking=false;targetIndex=0;
                    if(reply.ok&&preview.Count>0)targets=preview.ToArray();
                    else noticeTool=preview.FirstOrDefault()??L("Aucun résultat","No results");
                    preview.Clear();
                }
                if(op=="login"||op=="logout")activeAlias="";
                if(op=="login")sessionName=reply.ok?preview.First():"";
                if(op=="logout")sessionName="";
            }catch(Exception e){noticeTool=Safe(e.Message);}
            pending=null;lastFrame=null;
        }
        if(lastFrame!=null)return;
        row=0;lastFrame="extra";
        if(pending!=null)Center(Color.Cyan,L("Opération en cours…","Working…"));
        else if(targets!=null)DrawTargets();
        else if(typing){
            Section(caption);Gap();
            if(PickKind()!="")Center(Color.Yellow,L("F2 : choisir par nom","F2: select by name"));
            if(pickedLabel!="")Line(Color.Cyan,pickedLabel);
            if(op=="login"){
                Center(Color.Yellow,L("Uniquement le jeton du bot. Ne le partage jamais.","Bot token only. Never share it."));
                Center(Color.Gray,L("Vide : variable DISCORD_BOT_TOKEN","Blank: DISCORD_BOT_TOKEN environment variable"));
                Center(Color.White,buffer.Length>0?"••••••••":"_");
            }else {string line=buffer.Replace("\n","  /  ");int n=Math.Max(20,(height-6)*(width-2));PageLines(new[]{"> "+(line.Length>n?"…"+line.Substring(line.Length-n):line)+"_"});}
            if(noticeTool!="")Line(Color.Yellow,noticeTool); 
        }else if(confirmBot){
            Section(L("CONFIRMATION","CONFIRM"));
            Center(Color.Yellow,L("Y : confirmer    Échap : annuler","Y: confirm    Esc: cancel"));
            if(op=="delete_msg")Center(Color.Red,L("Suppression définitive","Permanent deletion"));
            if(op=="reply_msg"||op=="edit_msg")Center(Color.Gray,L("Mentions désactivées","Mentions disabled"));
            if(op.EndsWith("send"))Center(Color.Gray,L("Mentions désactivées · un seul message","Mentions disabled · one message"));
            var data=new List<string>{ActionTitle()};
            if(pickedLabel!="")data.Add(pickedLabel);
            if(op=="hook_send")data.Add("Webhook · "+selectedHook);
            else if(op.EndsWith("send")||op.EndsWith("_msg"))data.Add(activeAlias+" · "+sessionName);
            for(int i=0;i<argsBot.Count;i++)data.Add(questions[i]+" : "+argsBot[i]);
            if(tool>=25&&tool<=27)data.AddRange(preview);
            PageLines(data);
        }else if(Controlled()&&HasImage())DrawAsset();
        else if(Controlled()){
            if(sessionName!="")Center(Color.Green,activeAlias+" "+sessionName);
            if(botGroup==5&&preview.Count>0&&preview[0].StartsWith("https://"))Center(Color.Yellow,L("C : copier le lien","C: copy link"));
            if(sessionName!=""&&botGroup>=0)Center(Color.Cyan,"[1] "+BotChoices()[botItem]+L("   [B] Changer de bot","   [B] Switch bot"));
            if(noticeTool!="")Line(Color.Yellow,noticeTool);
            Gap();PageLines(preview);
        }else if(tool==29||tool==32)DrawLocalSecurity();
        else if(tool>=25&&tool<=27)DrawSystem();
        else{
            if(tool==18&&op=="hook_send")Center(Color.Green,"Webhook · "+selectedHook);
            else Center(sessionName==""?Color.Yellow:Color.Green,sessionName==""?L("B : connecter un bot officiel","B: connect an official bot"):activeAlias+" · "+sessionName);
            if(sessionName!=""&&tool!=18)Center(Color.Gray,L("B : déconnecter   I : état du bot","B: disconnect   I: bot status"));
            Gap();
            int i=0;foreach(string label in Actions())Line(Color.Cyan,"  ["+(++i)+"]  "+label);
            Gap();if(noticeTool!="")Line(Color.Yellow,noticeTool);
            PageLines(preview);
        }
        while(row<height)Gap();Console.ResetColor();
    }
    string ActionTitle(){
        if(op.EndsWith("send"))return L("Envoyer le message","Send message");
        if(op.EndsWith("_msg"))return BotChoices()[botItem];
        if(op=="invite_once")return L("Créer une invitation · 1 utilisation · 1 h","Create invite · one use · 1 h");
        if(op=="logout")return L("Déconnecter le bot et arrêter ses activités","Disconnect bot and stop activities");
        if(op=="clean")return L("Supprimer les fichiers temporaires indiqués","Delete listed temporary files");
        if(op=="install")return L("Installer cette mise à jour","Install this update");
        if(english)return "Action: "+op;return "Action : "+new Dictionary<string,string>{{"send","Envoyer le message"},{"delete","Supprimer le webhook"},{"rename","Renommer le webhook"},{"create","Créer le webhook"},{"nick","Modifier le surnom"},{"react","Ajouter la réaction"},{"rotate","Démarrer la rotation"},{"stop","Arrêter la rotation"},{"join","Rejoindre le vocal"},{"leave","Quitter le vocal"}}[op];
    }
}





