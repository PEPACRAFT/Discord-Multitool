using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Color=System.ConsoleColor;
partial class Scout {

    string manualId,checkedId,feedback="";
    Color feedbackColor;
    string CheckHint(){return L("[Entrée] Copier · hors ligne","[Enter] Copy · offline");}
    void CheckLine(){
        int delay=(int)Math.Ceiling((due-DateTime.UtcNow).TotalSeconds);
        if(feedback.Length>0)Line(feedbackColor,feedback);
        if(delay>0)Line(Color.Yellow,L("Prochaine vérification possible dans ","Next check available in ")+delay+" s");
    }
    void CheckSelected(){
        if(mode==0)paused=true;
        lastFrame=null;
        if(cursor<0||cursor>=Size())return;
        try{
            System.Windows.Forms.Clipboard.SetText(Entry(cursor).Split('\t')[0]);
            feedback=L("Copié · disponibilité inconnue","Copied · availability unknown");
            feedbackColor=Color.Cyan;
        }catch{feedback=L("Copie impossible","Copy failed");feedbackColor=Color.Yellow;}
    }
    void ManualResult(HttpResponseMessage response,string body){
        if(response.StatusCode!=HttpStatusCode.OK){
            if((int)response.StatusCode==429){
                ProcessResponse(response,body);
                feedback=manualId+L(" · HTTP 429 · Limite atteinte"," · HTTP 429 · Rate limited");
            }else{
                WaitFor((int)response.StatusCode>=500?60:5);
                feedback=manualId+" · "+HttpError(response,body);
            }
            return;
        }
        var obj=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(body);
        if(obj==null || !obj.ContainsKey("taken") || !(obj["taken"] is bool))
            throw new FormatException(L("Réponse Discord inattendue","Unexpected Discord response"));
        double delay=5;
        if(Header(response,"X-RateLimit-Remaining",-1)==0)
            delay=Math.Max(delay,Header(response,"X-RateLimit-Reset-After",60)+1);
        WaitFor(delay);
        bool taken=(bool)obj["taken"];
        string result=taken?"OCCUPÉ":"LIBRE";
        checkedId=manualId;
        feedbackColor=taken?Color.Red:Color.Green;
        feedback=manualId+" · ["+result+"]  "+DateTime.Now.ToString("HH:mm:ss");
        past[manualId]=result;
        File.AppendAllText(journal,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\t"+result+"\t"+manualId+"\tManuel"+Environment.NewLine,System.Text.Encoding.UTF8);
        if(!taken)File.AppendAllText(root+"disponible.txt",(File.Exists(root+"disponible.txt")?Environment.NewLine:"")+manualId);
    }
    void FinishManual(System.Threading.Tasks.Task<HttpResponseMessage> done){
        try{
            using(var r=done.GetAwaiter().GetResult())ManualResult(r,r.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        }catch(Exception e){
            feedbackColor=Color.Yellow;
            feedback=manualId+" · "+NetworkError(e);
            if(DateTime.UtcNow>=due)WaitFor(30);
        }finally{manualId=null;lastFrame=null;}
    }
}
