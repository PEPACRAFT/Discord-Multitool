using System;
using System.IO;
using System.Text;
using System.Net.Http;
using System.Threading.Tasks;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Color=System.ConsoleColor;
partial class Scout{
    int tool,sel,scroll,field,paintColor=0x5865F2;
    string buffer="",noticeTool="",outputText="",caption="";
    string[] embed={"","","5865F2","",""};
    bool typing;
    ulong mask;
    List<string> preview=new List<string>();
    Task<string[]> invite;
    string[] Names(){return new[]{"","Timestamps","Snowflake ID","Markdown",L("Créateur d’embed","Embed Builder"),L("Couleurs","Colors"),L("Permissions","Permissions"),L("Invitation","Invite"),"Wrapped","3C","3L","4C","4L",L("Mining français","French mining"),L("Mining anglais","English mining"),"",L("Récents","Recent")};}
    string ToolTitle(){if(Controlled())return botGroup<0?"BOT CONTROL":BotCategories()[botGroup].ToUpperInvariant();if(tool==33)return HubName().ToUpperInvariant();if(tool>=17)return ExtraTitle();return new[]{"","TIME","SNOWFLAKE","MARKDOWN","EMBED",L("COULEURS","COLOR"),"PERMISSIONS",L("INVITATION","INVITE"),"WRAPPED","","","","","","","",L("RECENTS","RECENT")}[tool];}
    bool Typing(){return typing||editLogo||searching;}
    void Edit(string prompt,string content=""){typing=true;buffer=content;caption=prompt;noticeTool="";lastFrame=null;}
    void OpenTool(int id){
        hubReturn=0;SwitchScreen(false);tool=id;lastFrame=null;typing=false;noticeTool=outputText="";preview.Clear();scroll=sel=0;
        if(id>=17){if(id!=18)RememberTool(id);SetupExtra();return;} if(id==8)ResetWrap();if(id<=8)RememberTool(id);
        if(id==1){tool=0;page=0;choice=Array.IndexOf(homeOrder,4);StartStamp();}
        if(id>=9&&id<=14){
            if(id>=13){Navigate(id==13?4:5,0);return;}
            Navigate(id<11?1:2,(id-9)%2);MenuKey(ConsoleKey.Enter);return;
        }
        if(id==2||id==3||id==5||id==7)StartEdit();
        if(id==4)BuildEmbed();
        if(id==6)outputText=mask.ToString();
    }
    void StartEdit(){
        if(tool==2)Edit(L("Identifiant Discord","Discord ID"));
        if(tool==3){Edit("Markdown",outputText);caret=buffer.Length;help=false;reveal=false;}
        if(tool==5)Edit("HEX #5865F2   /   RGB 88 101 242");
        if(tool==7)Edit(L("Code ou lien · Entrée interroge Discord","Code or link · Enter queries Discord"));
        if(tool==6)Edit(L("Valeur décimale","Decimal value"),mask.ToString());
    }
    static string Safe(string s){return new string((s??"").Where(c=>!char.IsControl(c)&&CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.Format).ToArray());}
    static int ParseColor(string s){
        s=s.Trim().TrimStart('#');
        if(Regex.IsMatch(s,"^[0-9a-fA-F]{6}$"))return Convert.ToInt32(s,16);
        string[] v=Regex.Split(s,@"[ ,;]+");
        if(v.Length!=3)throw new FormatException("HEX / RGB");
        return (byte.Parse(v[0])<<16)+(byte.Parse(v[1])<<8)+byte.Parse(v[2]);
    }
    void BuildEmbed(){
        int rgb=ParseColor(embed[2]);
        var data=new Dictionary<string,object>{{"color",rgb}};
        if(embed[0]!="")data["title"]=embed[0];
        if(embed[1]!="")data["description"]=embed[1];
        if(embed[3]!="")data["url"]=embed[3];
        if(embed[4]!="")data["footer"]=new{text=embed[4]};
        paintColor=rgb;
        outputText=embed[0]+embed[1]+embed[4]==""?"":new JavaScriptSerializer().Serialize(new{embeds=new[]{data},allowed_mentions=new{parse=new string[0]}});
    }
    string[] EmbedLabels(){return new[]{L("Titre","Title"),"Description",L("Couleur","Color"),"URL",L("Pied de page","Footer")};}
    static string Markdown(string text){
        text=Regex.Replace(text,@"\|\|(.+?)\|\|","████");
        text=Regex.Replace(text,@"\[([^\]]+)\]\([^)]+\)","$1 ↗");
        text=Regex.Replace(text,@"(\*\*|__|~~|`|\*)(.+?)\1","$2");
        return Regex.Replace(text,@"(?m)^#{1,3} (.+)$","▌ $1").Replace("> ","│ ");
    }
    void Submit(){
        string s=buffer.Trim();
        if(tool==2){
            ulong id=ulong.Parse(s,NumberStyles.None);
            DateTime date=new DateTime(2015,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(id>>22);
            if(id==0||date>DateTime.UtcNow.AddMinutes(1))throw new FormatException("ID");
            outputText="<t:"+((date.Ticks-621355968000000000L)/10000000)+":F>";
            preview=new List<string>{"ID    "+id,"UTC   "+date.ToString("yyyy-MM-dd HH:mm:ss.fff"),L("Heure locale   ","Local time   ")+date.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"),L("Âge de cet ID : ","ID age: ")+Relative(date-DateTime.UtcNow),outputText,"Worker : "+((id>>17)&31),L("Processus : ","Process: ")+((id>>12)&31),L("Incrément : ","Increment: ")+(id&4095)};
        }
        if(tool==3){
            if(buffer.Length>4000)throw new FormatException();outputText=buffer;preview=Markdown(buffer).Replace("\r","").Split('\n').ToList();
        }
        if(tool==4){
            if(field==2)s=ParseColor(s).ToString("X6");
            Uri url;
            if(field==3&&s!=""&&(!Uri.TryCreate(s,UriKind.Absolute,out url)||(url.Scheme!="https"&&url.Scheme!="http")))throw new FormatException("URL");
            if(s.Length>new[]{256,4096,6,2048,2048}[field] || s.Length+new[]{0,1,4}.Where(i=>i!=field).Sum(i=>embed[i].Length)>6000 && field!=3 && field!=2)throw new FormatException("Length");
            embed[field]=s;BuildEmbed();
        }
        if(tool==5){
            paintColor=ParseColor(s);outputText="#"+paintColor.ToString("X6");
            preview=new List<string>{"HEX     "+outputText,"RGB     "+(paintColor>>16)+"   "+((paintColor>>8)&255)+"   "+(paintColor&255),"INT     "+paintColor};
        }
        if(tool==6){mask=ulong.Parse(s);outputText=mask.ToString();}
        if(tool==7){
            var m=Regex.Match(s,@"^(?:(?:https?://)?(?:www\.)?(?:discord\.gg/|discord\.com/invite/))?([a-zA-Z0-9_-]{1,64})/?(?:\?[^\s]*)?$",RegexOptions.IgnoreCase);
            if(!m.Success)throw new FormatException("Invite");
            if(invite!=null)throw new InvalidOperationException();
            outputText="https://discord.gg/"+m.Groups[1].Value;
            invite=FetchInvite(m.Groups[1].Value);preview.Clear();
        }
        typing=false;scroll=0;noticeTool="";
    }
    async Task<string[]> FetchInvite(string code){
        using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(12)})
        using(var r=await client.GetAsync("https://discord.com/api/v10/invites/"+code+"?with_counts=true")){
            if(!r.IsSuccessStatusCode)return new[]{"HTTP "+(int)r.StatusCode+"  "+r.ReasonPhrase};
            var obj=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await r.Content.ReadAsStringAsync());
            Func<Dictionary<string,object>,string,string> get=(o,k)=>o!=null&&o.ContainsKey(k)&&o[k]!=null?Clean(o[k].ToString()):"—";
            Func<string,string> name=k=>get(obj.ContainsKey(k)?obj[k] as Dictionary<string,object>:null,"name");
            return new[]{L("Serveur : ","Server: ")+name("guild"),L("Salon : ","Channel: ")+name("channel"),L("Membres ≈ ","Members ≈ ")+get(obj,"approximate_member_count"),L("En ligne ≈ ","Online ≈ ")+get(obj,"approximate_presence_count"),"Expiration : "+get(obj,"expires_at")};
        }
    }
    static readonly string[] permissions=("CREATE_INSTANT_INVITE KICK_MEMBERS BAN_MEMBERS ADMINISTRATOR MANAGE_CHANNELS MANAGE_GUILD ADD_REACTIONS VIEW_AUDIT_LOG PRIORITY_SPEAKER STREAM VIEW_CHANNEL SEND_MESSAGES SEND_TTS_MESSAGES MANAGE_MESSAGES EMBED_LINKS ATTACH_FILES READ_MESSAGE_HISTORY MENTION_EVERYONE USE_EXTERNAL_EMOJIS VIEW_GUILD_INSIGHTS CONNECT SPEAK MUTE_MEMBERS DEAFEN_MEMBERS MOVE_MEMBERS USE_VAD CHANGE_NICKNAME MANAGE_NICKNAMES MANAGE_ROLES MANAGE_WEBHOOKS MANAGE_GUILD_EXPRESSIONS USE_APPLICATION_COMMANDS REQUEST_TO_SPEAK MANAGE_EVENTS MANAGE_THREADS CREATE_PUBLIC_THREADS CREATE_PRIVATE_THREADS USE_EXTERNAL_STICKERS SEND_MESSAGES_IN_THREADS USE_EMBEDDED_ACTIVITIES MODERATE_MEMBERS VIEW_CREATOR_MONETIZATION_ANALYTICS USE_SOUNDBOARD CREATE_GUILD_EXPRESSIONS CREATE_EVENTS USE_EXTERNAL_SOUNDS SEND_VOICE_MESSAGES - SET_VOICE_CHANNEL_STATUS SEND_POLLS USE_EXTERNAL_APPS PIN_MESSAGES BYPASS_SLOWMODE").Split(' ');
    void ToolKey(ConsoleKeyInfo info){
        lastFrame=null;noticeTool="";
        var k=info.Key;
        if(tool==33){HubKey(info);return;}
        if(tool>=17){ExtraKey(info);return;}
        if(tool==8 && searching){FilterKey(info);return;}
        if(tool==3 && MarkdownKey(info))return;
        if(typing){
            if(k==ConsoleKey.Escape){typing=false;if(outputText==""&&tool!=4)Navigate(0,0);return;}
            if(k==ConsoleKey.Enter){
                if((info.Modifiers&ConsoleModifiers.Shift)!=0&&(tool==3||tool==4&&field==1)){buffer+="\n";return;}
                try{Submit();}catch(Exception){noticeTool=L("Valeur invalide. Vérifie le format et la longueur.","Invalid format or length.");}return;
            }
            if(k==ConsoleKey.Backspace&&buffer.Length>0)buffer=buffer.Substring(0,buffer.Length-1);
            else if(k==ConsoleKey.Delete)buffer="";
            else if(k==ConsoleKey.V&&(info.Modifiers&ConsoleModifiers.Control)!=0){
                try{buffer+=System.Windows.Forms.Clipboard.GetText();}catch(Exception){noticeTool=L("Presse-papiers indisponible","Clipboard unavailable");}
            }else if(!char.IsControl(info.KeyChar))buffer+=info.KeyChar;
            if(buffer.Length>10000)buffer=buffer.Substring(0,10000);
            return;
        }
        k=Direction(k);
        if(k==QuitShortcut){quit=true;return;}
        if(k==ConsoleKey.Escape){
            if(tool==8&&WrappedBack())return;
            Navigate(0,0);return;
        }
        int move=k==ConsoleKey.UpArrow||k==ConsoleKey.LeftArrow?-1:k==ConsoleKey.DownArrow||k==ConsoleKey.RightArrow?1:0;
        int digit=(int)k-(int)ConsoleKey.D1;
        if(digit<0||digit>8)digit=(int)k-(int)ConsoleKey.NumPad1;
        if(tool==8){WrappedKey(k,move);return;}
        if(tool==16){
            int count=used.Count;if(count==0)return;
            sel=(sel+move+count)%count;
            if(digit>=0&&digit<count)sel=digit;else if(k!=ConsoleKey.Enter)return;
            int recent=used[sel];
            if(recent==17||recent==18||recent==30)OpenHub(Hooks);
            else if(recent>=19&&recent<=24||recent==28||recent==31)OpenHub(Bots);
            else OpenTool(recent);return;
        }
        if(k==ConsoleKey.C&&outputText!=""){
            try{System.Windows.Forms.Clipboard.SetText(outputText);noticeTool=L("Copié !","Copied!");}catch(Exception){noticeTool=L("Presse-papiers indisponible","Clipboard unavailable");}return;
        }
        if(tool==4){
            if(digit>=0&&digit<5){field=digit;Edit(EmbedLabels()[digit],embed[digit]);}
            if(k==ConsoleKey.R){embed=new[]{"","","5865F2","",""};BuildEmbed();}
        }else if(k==ConsoleKey.E && invite==null)StartEdit();
        else if(tool==6){
            do{sel=(sel+move+permissions.Length)%permissions.Length;}while(permissions[sel]=="-"&&move!=0);
            if(k==ConsoleKey.Spacebar||k==ConsoleKey.Enter)mask^=1UL<<sel;
            if(k==ConsoleKey.R)mask=0;
            outputText=mask.ToString();
        }else scroll=Math.Max(0,scroll+move);
    }
}





