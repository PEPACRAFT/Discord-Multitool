using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Color=System.ConsoleColor;
partial class Scout {

    int scenario,threshold,capacity,delay;
    bool gate;
    string[] SecurityNames(){return english?new[]{"Self-OSINT","Anti-Grabber","Webhook","Server audit","Anti-raid"}:new[]{"Self-OSINT","Anti-Grabber","Webhook","Audit rôles","Anti-raid"};}
    string SecurityTitle(){return new[]{"SELF OSINT","ANTI GRAB","WEBHOOK",L("AUDIT ROLES","ROLE AUDIT"),"ANTI RAID"}[tool-28];}
    string SecurityHelp(){
        switch(tool){
        case 28:return L("B connecte ton bot officiel. Appuie sur 1 et saisis ton propre identifiant Discord.|Pour le copier, active le mode développeur de Discord, puis fais un clic droit sur ton profil.|La vue est limitée aux champs publics accessibles au bot. Vérifie aussi manuellement ta bio et tes connexions.","B connects your official bot. Press 1 and enter your own Discord ID.|Enable Discord developer mode and right-click your profile to copy the ID.|This view covers bot-visible public fields only. Review your bio and connections manually.");
        case 29:return L("Entrée ouvre un sélecteur. Choisis un script texte local de 4 Mio maximum.|Le contenu est lu sans exécution ni envoi. Les alertes indiquent les lignes à examiner, sans révéler leur contenu.|Un outil légitime peut déclencher ces alertes. Aucun résultat ne garantit la sécurité. En cas de doute, ne lance pas le fichier.","Press Enter to select a local text script up to 4 MiB.|The file is read without running or uploading it. Findings reference lines without displaying their contents.|Legitimate tools may trigger alerts. No result guarantees safety. Do not run suspicious files.");
        case 30:return L("B connecte ton bot. Dans Bot et système > Webhooks, liste les identifiants du salon.|1 puis l’identifiant du webhook créé par ce bot. Ne colle pas son URL secrète.|Le rapport distingue les droits du bot dans le salon et le lien du webhook. Aucun message envoyé.","Connect with B. In Bot and system > Webhooks, list IDs for the channel.|Press 1 and enter the ID of a webhook created by this bot. Never paste the secret URL.|This shows bot permissions in the channel, not URL permissions. Nothing is sent.");
        case 31:return L("B connecte ton bot. Choisis un serveur que tu administres et copie son identifiant.|1 puis Entrée sur cet identifiant. Examine d’abord @everyone et les rôles administrateurs.|Les droits sensibles sont parfois justifiés. Vérifie les exceptions de salon avant toute modification manuelle.","Connect your bot with B. Copy the ID of a server you administer.|Press 1, enter the ID and review @everyone and administrator roles first.|Some grants may be intentional. Check channel overrides before manual changes.");
        default:return L("Tout est fictif et local. Aucune connexion ou requête Discord.|Choisis un réglage avec ↑ ↓ et modifie-le avec ← →. R réinitialise.|Le modèle simule six fenêtres de 10 s. Une alerte se déclenche au seuil. Le sas met les nouvelles entrées en attente après le délai choisi.|Le traitement des demandes commence dès le déclenchement du sas. Le modèle ne prédit pas les protections réelles de Discord.","This is a local model. No Discord requests.|Use Up and Down to select a setting and Left or Right to adjust. R resets.|Six ten-second intervals are simulated. The alert triggers at the threshold. The gate queues incoming requests after the selected delay.|Review starts as soon as the gate activates. These estimates do not predict Discord behavior.");
        }
    }
    void ResetLocalSecurity(){scenario=1;threshold=10;capacity=5;delay=1;gate=true;sel=scroll=0;}
    Reply ScanText(string file){
        var result=new List<string>();
        try{
            if((File.GetAttributes(file)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new InvalidDataException();
            string src;
            using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(f.Length>4194304||f.Length==0)throw new InvalidDataException();
                using(var r=new StreamReader(f,new UTF8Encoding(false,true),true))src=r.ReadToEnd();
            }
            if(src.Contains("\0"))throw new InvalidDataException();
            string[] lines=src.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            string[] rules={@"\b(?:cookies?|login data|local state|local storage|keyring|credentials?|passwords?|leveldb|cryptunprotectdata)\b",
                @"(?:discord(?:app)?\.com/api/(?:v\d+/)?webhooks/|webhook_url|webhookurl)",
                @"(?:\b(?:requests|axios|httpx)\.post\b|\bfetch\s*\(|invoke-restmethod|uploadstring|sendasync|xmlhttprequest)",
                @"(?:\b(?:eval|exec|iex|invoke-expression)\b|\bnew\s+Function\s*\(|-encodedcommand)",
                @"(?:frombase64string|base64\.b64decode|\batob\s*\(|[a-z0-9+/]{300,}={0,2})",
                @"(?:\b(?:pynput|keylogger|keyboard\.on_press|screenshot|getclipboarddata|imagegrab)\b)",
                @"(?:schtasks|currentversion[\\/]+run\b|register-scheduledtask|add-mppreference|set-mppreference)"};
            string[] labels=english?new[]{"Sensitive storage","Webhook reference","Network or upload","Dynamic execution","Encoded data","Input, screen or clipboard","Startup or security configuration"}:
                new[]{"Stockage sensible","Référence à un webhook","Réseau ou envoi de données","Exécution dynamique","Données encodées","Saisie, écran ou presse-papiers","Démarrage ou paramètres de sécurité"};
            bool sensitive=false,network=false;
            for(int i=0;i<rules.Length;i++){
                var re=new Regex(rules[i],RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(500));
                var hits=new List<int>();int total=0;
                for(int j=0;j<lines.Length;j++)if(re.IsMatch(lines[j])){total++;if(hits.Count<6)hits.Add(j+1);}
                if(total==0)continue;
                if(i==0||i==5)sensitive=true;
                if(i==1||i==2)network=true;
                result.Add(labels[i]+L(" · lignes "," · lines ")+String.Join(", ",hits)+(total>6?" … ("+total+")":""));
            }
            if(sensitive&&network)result.Insert(0,L("PRUDENCE : données sensibles et réseau dans le même script.","CAUTION: sensitive data and network references in the same file."));
            if(result.Count==0)result.Add(L("Aucun motif détecté par ces règles.","No matches for these rules."));
            result.Insert(0,Safe(Path.GetFileName(file))+"  ·  "+lines.Length+L(" lignes"," lines"));
            result.Add(L("Analyse statique partielle. Aucun verdict de sécurité.","Partial static scan. Not a safety verdict."));
            return new Reply{ok=true,lines=result.ToArray()};
        }catch(Exception){return new Reply{ok=false,lines=new[]{L("Analyse incomplète. Choisis un script texte local lisible de 4 Mio maximum.","Incomplete scan. Choose a readable local text script up to 4 MiB.")}};}
    }
    void LocalSecurityKey(ConsoleKey k){
        if(tool==29){
            if(k==ConsoleKey.UpArrow)scroll=Math.Max(0,scroll-1);
            if(k==ConsoleKey.DownArrow)scroll++;
            if(k!=ConsoleKey.Enter)return;
            using(var pick=new System.Windows.Forms.OpenFileDialog{RestoreDirectory=true,Filter="Scripts|*.py;*.ps1;*.js;*.ts;*.vbs;*.cmd;*.bat;*.txt;*.sh;*.lua;*.cs|*.*|*.*"}){
                if(pick.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                string path=pick.FileName;
                if(new Uri(path).IsUnc || new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network){noticeTool=L("Fichier local uniquement.","Local file only.");return;}
                preview.Clear();scroll=0;op="scan";noticeTool="";pending=Task.Run(()=>ScanText(path));
            }
            return;
        }
        if(k==ConsoleKey.R){ResetLocalSecurity();return;}
        if(k==ConsoleKey.UpArrow)sel=(sel+4)%5;
        if(k==ConsoleKey.DownArrow)sel=(sel+1)%5;
        int d=k==ConsoleKey.LeftArrow?-1:k==ConsoleKey.RightArrow||k==ConsoleKey.Spacebar?1:0;
        if(d==0)return;
        switch(sel){
        case 0:scenario=(scenario+3+d)%3;break;
        case 1:threshold=Math.Min(50,Math.Max(1,threshold+d));break;
        case 2:gate=!gate;break;
        case 3:delay=Math.Min(5,Math.Max(0,delay+d));break;
        case 4:capacity=Math.Min(50,Math.Max(0,capacity+d));break;
        }
    }
    int[] Model(){
        int[] events=new[]{new[]{1,2,1,3,2,1},new[]{2,6,16,24,12,4},new[]{12,18,22,25,26,22}}[scenario];
        int alert=-1,queued=0,passed=0,reviewed=0;
        for(int i=0;i<events.Length;i++){
            if(alert<0&&events[i]>=threshold)alert=i;
            if(gate&&alert>=0&&i>=alert+delay){
                queued+=events[i];int handled=Math.Min(queued,capacity);queued-=handled;reviewed+=handled;
            }else passed+=events[i];
        }
        return new[]{events.Sum(),alert,passed,queued,reviewed};
    }
    void DrawLocalSecurity(){
        if(tool==29){
            Center(Color.Cyan,L("Entrée : sélectionner un script local","Enter: select a local script"));
            Center(Color.Gray,L("Lecture seule · aucune exécution · aucun envoi","Read only · no execution · no upload"));
            if(noticeTool!="")Line(Color.Yellow,noticeTool);
            Gap();PageLines(preview);return;
        }
        Center(Color.Yellow,L("Simulation locale · 60 s fictives","Local simulation · 60 simulated seconds"));
        string[] labels=english?new[]{"Scenario","Alert / 10 s","Review gate","Delay","Reviews / 10 s"}:new[]{"Scénario","Seuil / 10 s","Sas de contrôle","Délai","Contrôles / 10 s"};
        string[] values={(english?"Normal Burst Sustained":"Normal Pic Soutenu").Split(' ')[scenario],threshold.ToString(),gate?"ON":"OFF",delay*10+" s",capacity.ToString()};
        for(int i=0;i<5;i++)Center(i==sel?Color.Cyan:Color.Gray,(i==sel?"► ":"  ")+labels[i].PadRight(19)+"‹ "+values[i].PadRight(8)+" ›");
        var r=Model();
        Section(r[0]+L(" arrivées"," arrivals"));
        Center(Color.White,L("Alerte : ","Alert: ")+(r[1]<0?L("aucune","none"):"T+"+r[1]*10+" s"));
        Center(Color.White,L("Sans contrôle : ","Unchecked: ")+r[2]);
        Center(Color.White,L("Traités : ","Reviewed: ")+r[4]+L("   En attente : ","   Pending: ")+r[3]);
        Center(Color.Yellow,Keys+L(" : régler   R : réinitialiser"," : adjust   R: reset"));
    }
}
