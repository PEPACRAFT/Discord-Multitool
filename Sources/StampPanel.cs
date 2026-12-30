using System;
using Color=System.ConsoleColor;
partial class Scout {
    void StampPanel(){
        bool room=height>=12;
        string arrows=controls==1?"Z/S":controls==2?"W/S":"↑ ↓";
        if(step==-1){
            Section(L("CHOISIS UNE VILLE","CHOOSE A CITY"));
            if(room)Gap();
            int lines=Math.Min(7,Math.Max(1,height-(room?6:4)));
            int start=Math.Max(0,Math.Min(city-lines/2,cities.Count-lines));
            for(int i=start;i<start+lines;i++){
                string local=TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,cities[i].zone).ToString("HH:mm");
                Center(i==city?Color.Cyan:Color.Gray,(i==city?"►  ":"   ")+CityName(i).PadRight(25)+local);
            }
            if(room)Gap();
            Center(Color.White,arrows+L(" : Ville    Entrée : Valider"," : City    Enter : Confirm"));
            Center(Color.Yellow,width<55?L("B : Bruxelles   P : Paris","B : Brussels   P : Paris"):L("B : Bruxelles     P : Paris     Début : Heure du PC","B : Brussels     P : Paris     Home : Computer time"));
            return;
        }
        Section(CityName(city)+"   /   "+L("V : Changer de ville","V : Change city"));
        if(step==7){
            var preview=Previews(DateTime.UtcNow);
            if(room)Gap();
            for(int i=0;i<7;i++){
                string s=(style==i?"►  ":"   ")+Tag(i).PadRight(22)+preview[i];
                Line(style==i?Color.Cyan:Color.Gray,new string(' ',Math.Max(0,(width-59)/2))+s);
            }
            if(room)Gap();
            Center(Color.Yellow,arrows+L(" : Format    C : Copier    N : Nouvelle date"," : Format    C : Copy    N : New date"));
            Center(Color.Green,copyStatus);
            return;
        }
        if(room)Gap();
        if(step==6){
            Center(Color.White,L("Cette heure existe deux fois. Choisis l’occurrence.","This time occurs twice. Choose one."));
            for(int i=0;i<2;i++)Center(i==fold?Color.Cyan:Color.Gray,(i==fold?"► ":"  ")+(i==0?L("Première","First"):L("Deuxième","Second"))+"   "+entered.ToString("HH:mm")+"   "+(entered-offsets[i]).ToString("HH:mm")+" UTC");
            Center(Color.Yellow,arrows+L(" : Choisir    Entrée : Valider"," : Choose    Enter : Confirm"));return;
        }
        var names=english?new[]{"Day","Month","Year","Hour","Minutes","Seconds"}:new[]{"Jour","Mois","Année","Heure","Minutes","Secondes"};
        string[] ranges={"01 – 31","01 – 12","1000 – 9998","00 – 23","00 – 59","00 – 59"};
        Center(Color.Gray,(step+1)+" / 6     "+new string('█',step+1)+new string('░',5-step));
        if(room)Gap();
        Center(Color.White,names[step].ToUpperInvariant()+"    "+ranges[step]);
        Center(Color.Cyan,"[  "+(digits==""?fields[step]:digits)+"  ]");
        if(room)Gap();
        var values=(string[])fields.Clone();
        if(digits!="")values[step]=digits;
        Center(Color.White,string.Join(" / ",values,0,3)+"      "+string.Join(" : ",values,3,3));
        if(room)Gap();
        Center(Color.Yellow,width<55?L("Chiffres · Entrée : Valider","Digits · Enter : Confirm"):L("Tape une valeur ou utilise ","Type a value or use ")+arrows+L("    Entrée : Valider","    Enter : Confirm"));
        Center(Color.Gray,width<65?L("Échap : Champ précédent","Esc : Previous field"):L("Entrée garde la valeur affichée. Échap revient au champ précédent.","Enter keeps this value. Esc goes back one field."));
        if(dateError!="")Center(Color.Red,dateError);
    }
}

