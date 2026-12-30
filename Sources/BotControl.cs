using System;
using System.Linq;
using System.Threading.Tasks;
using Color=System.ConsoleColor;

partial class Scout {
    int botGroup=-1,botItem;
    string[] BotCategories(){return L("Profil|Messages|Serveurs|Vocal|Informations|Invitations","Profile|Messages|Servers|Voice|Information|Invites").Split('|');}
    static readonly string[] botCommands={
        "nick rotate stop state",
        "bot_send react reply_msg edit_msg delete_msg",
        "servers server audit",
        "join leave",
        "user self channel_info role_info avatar banner assets badges cdn metadata",
        "bot_link invite_once"
    };
    string[] BotChoices(){
        if(botGroup<0)return BotCategories();
        return new[]{
            L("Changer le surnom|Démarrer les activités|Arrêter les activités|État du bot","Change nickname|Start activities|Stop activities|Bot status"),
            L("Envoyer un message|Ajouter une réaction|Répondre à un message|Modifier un message du bot|Supprimer un message du bot","Send a message|Add a reaction|Reply to a message|Edit a bot message|Delete a bot message"),
            L("Mes serveurs|Détails du serveur|Audit des rôles","My servers|Server details|Role audit"),
            L("Rejoindre en sourdine|Quitter le vocal","Join muted|Leave voice"),
            L("Utilisateur|Mon profil public|Salon|Rôle|Télécharger un avatar|Télécharger une bannière|Images et émojis du serveur|Badges publics|Explorateur CDN|Métadonnées des pièces jointes","User|My public profile|Channel|Role|Avatar Downloader|Banner Downloader|Server Assets|Badge Explorer|Discord CDN Explorer|Attachment metadata"),
            L("Lien pour ajouter le bot|Invitation à usage unique · 1 h","Add bot link|Single-use invite · 1 h")
        }[botGroup].Split('|');
    }
    void DrawControl(){
        var labels=BotChoices();
        bool grid=botGroup<0;
        int cell=Math.Min(29,width/2);
        if(height>=17)Gap();
        Center(Color.Green,"● "+sessionName+(activeAlias==""?"":"  ·  "+activeAlias));
        if(height>labels.Length+4)Gap();
        if(!grid&&height>=labels.Length+4)Section(BotCategories()[botGroup].ToUpperInvariant()+(botGroup==4?"  ·  1–10":""));
        for(int i=0;i<labels.Length;i++){
            int col=grid?i%2:0;
            if(col==0)Gap();
            int x=grid?(width-2*cell)/2+col*cell:Math.Max(0,(width-40)/2);
            Console.SetCursorPosition(originX+x,originY+row-1);
            TextInk((sel==i?"►":" ")+"["+(i+1).ToString("00")+"] ",sel==i?Color.Yellow:Color.Blue,sel==i);
            TextInk(labels[i].PadRight(grid?cell-6:Math.Min(34,width-6)),sel==i?Color.Cyan:Color.White,sel==i);
            if(height>=Math.Max(15,labels.Length*2+7)&&(!grid||col==1))Gap();
        }
        if(height>labels.Length+5)Gap();
        if(height-row<2){Center(Color.Yellow,L("B : changer   F3 : déconnecter","B: switch   F3: disconnect"));return;}
        Center(Color.Yellow,L("[B] Changer de bot","[B] Switch bot"));
        Center(Color.Gray,noticeTool!=""?noticeTool:L("[F3] Déconnecter","[F3] Disconnect"));
        Console.ResetColor();
    }
    void ControlKey(ConsoleKey key){
        int n=BotChoices().Length;
        if(key==ConsoleKey.B){HubPanel(HubState.Pick);return;}
        if(key==ConsoleKey.F3){botItem=sel;OpenHubAction(19);ConfigureAction("logout");return;}
        int step=botGroup<0?2:1;
        switch(key){
            case ConsoleKey.UpArrow:sel=(sel+n-step)%n;return;
            case ConsoleKey.DownArrow:sel=(sel+step)%n;return;
            case ConsoleKey.LeftArrow:sel=(sel+n-1)%n;return;
            case ConsoleKey.RightArrow:sel=(sel+1)%n;return;
        }
        if(n==10&&(key==ConsoleKey.D0||key==ConsoleKey.NumPad0)){sel=9;key=ConsoleKey.Enter;}
        if(key!=ConsoleKey.Enter){
            int d=(int)key-(int)ConsoleKey.D1;
            if(d<0||d>=n)d=(int)key-(int)ConsoleKey.NumPad1;
            if(d<0||d>=n)return;
            sel=d;
            if(n==10&&d==0){noticeTool=L("Entrée : utilisateur   0 : métadonnées","Enter: user   0: metadata");return;}
        }
        if(botGroup<0){botGroup=sel;sel=0;return;}
        botItem=sel;
        string command=botCommands[botGroup].Split(' ')[sel];
        OpenHubAction(19);ConfigureAction(command);
    }
    bool Controlled(){return hubReturn==Bots&&tool==19;}
    void ReturnControl(){
        tool=33;width=0;hubReturn=0;argsBot.Clear();confirmBot=false;
        int group=botGroup;
        HubPanel(sessionName==""?HubState.Pick:HubState.Actions);
        if(group>=0&&sessionName!=""){botGroup=group;sel=botItem;}
    }
    string PickKind(){
        if(!Controlled()||!typing||argsBot.Count!=0)return "";
        switch(op){
            case "assets":case "nick":case "audit":case "server":return "guild";
            case "join":return "voice";
            case "role_info":return "role";
            case "channel_info":return "channel";
            case "metadata":case "reply_msg":case "edit_msg":case "delete_msg":case "bot_send":case "react":case "invite_once":return "text";
            default:return "";
        }
    }
    string[] targets;
    int targetIndex;
    string pickedLabel="";
    bool picking;
    bool TargetKey(ConsoleKey k){
        if(targets==null){
            string kind=PickKind();
            if(kind==""||k!=ConsoleKey.F2)return false;
            picking=true;noticeTool="";
            pending=Task.Run(()=>CallBot("targets",new[]{kind}));return true;
        }
        k=Direction(k);
        if(k==ConsoleKey.Escape){targets=null;if(op=="assets"&&argsBot.Count>0)ConfigureAction(op);return true;}
        if(k==ConsoleKey.Enter){
            var pair=targets[targetIndex].Split(new[]{'\t'},2);
            targets=null;pickedLabel=Safe(pair[1]);argsBot.Add(pair[0]);NextField();return true;
        }
        int shift=k==ConsoleKey.UpArrow?-1:k==ConsoleKey.DownArrow?1:k==ConsoleKey.PageUp?-8:k==ConsoleKey.PageDown?8:0;
        targetIndex=Math.Max(0,Math.Min(targets.Length-1,targetIndex+shift));return true;
    }
    void DrawTargets(){
        Section((targetIndex+1)+" / "+targets.Length);
        Center(Color.Gray,L("↑ ↓ · Entrée : choisir","↑ ↓ · Enter: choose"));
        int limit=height-3,start=Math.Max(0,Math.Min(targetIndex-limit/2,targets.Length-limit));
        for(int i=start;i<Math.Min(targets.Length,start+limit);i++)
            Line(i==targetIndex?Color.Cyan:Color.Gray,(i==targetIndex?"► ":"  ")+Safe(targets[i].Split('\t')[1]));
        Center(Color.Yellow,"ID "+targets[targetIndex].Split('\t')[0]);
    }
}

