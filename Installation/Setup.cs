using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
[assembly:AssemblyVersion("2.13.0.0")]
[assembly:AssemblyTitle("Installation de 04/05/2010")]
class Setup:Form {
    static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs");
    static string dest=Path.Combine(root,"04052010-2.13.0");
    Button action=new Button();
    ProgressBar bar=new ProgressBar();
    Label info=new Label();
    CheckBox shortcut=new CheckBox();
    bool working,done;
    Setup(){
        Text="04/05/2010   ·   Installation";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font=new Font("Segoe UI",10);ClientSize=new Size(570,350);BackColor=Color.FromArgb(21,22,30);ForeColor=Color.White;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        Controls.Add(new Label{Text="04/05/2010",Font=new Font("Segoe UI",25,FontStyle.Bold),Bounds=new Rectangle(28,19,490,55)});
        Controls.Add(new Label{Text="DISCORD MULTITOOL    /    2.13.0    /    WINDOWS x64",ForeColor=Color.FromArgb(148,162,255),Bounds=new Rectangle(33,79,510,30)});
        info.SetBounds(33,121,505,89);info.Text="Installation hors ligne pour ton compte Windows. Python est inclus.\n\n"+dest;
        shortcut.SetBounds(32,209,490,30);shortcut.Text="Créer un raccourci sur le Bureau";shortcut.Checked=true;
        bar.SetBounds(33,252,500,6);
        action.SetBounds(315,278,218,43);action.Text="Installer";action.BackColor=Color.FromArgb(76,88,207);action.FlatStyle=FlatStyle.Flat;action.FlatAppearance.BorderSize=0;
        action.Click+=Install;AcceptButton=action;Controls.AddRange(new Control[]{info,shortcut,bar,action});
        FormClosing+=(s,e)=>e.Cancel=working;
    }
    static void Extract(string path,IProgress<int> progress){
        using(var z=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("app.zip"))){
            int i=0;
            foreach(var entry in z.Entries){
                string f=Path.GetFullPath(Path.Combine(path,entry.FullName));
                if(!f.StartsWith(path+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                using(var src=entry.Open())using(var dst=new FileStream(f,FileMode.CreateNew,FileAccess.Write))src.CopyTo(dst);
                if(++i%25==0 && progress!=null)progress.Report(i*95/z.Entries.Count);
            }
        }
        foreach(string folder in new[]{"Historique","Sorties","Mises-a-jour"})Directory.CreateDirectory(Path.Combine(path,folder));
        AssemblyName.GetAssemblyName(Path.Combine(path,"Pseudo.exe"));
        var psi=new ProcessStartInfo(Path.Combine(path,@".venv\Scripts\python.exe"),@"-I -B -u Sources\bot_bridge.py"){
            WorkingDirectory=path,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
        };
        using(var p=Process.Start(psi)){
            p.StandardInput.WriteLine("{\"op\":\"ping\",\"args\":[]}");
            p.StandardInput.Close();
            if(!p.WaitForExit(30000)){p.Kill();throw new TimeoutException("Python ne répond pas.");}
            if(p.ExitCode!=0||!p.StandardOutput.ReadToEnd().Contains("discord.py"))throw new Exception("Le module Discord n’a pas démarré.");
        }
    }
    static void Link(){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Discord Multitool 2.13.0.lnk");
        if(File.Exists(link))throw new IOException();
        dynamic item=shell.CreateShortcut(link);item.TargetPath=Path.Combine(dest,"Pseudo.exe");item.WorkingDirectory=dest;item.Save();
    }
    async void Install(object sender,EventArgs e){
        if(done){try{Process.Start(new ProcessStartInfo(Path.Combine(dest,"Pseudo.exe")){WorkingDirectory=dest});Close();}catch(Exception ex){MessageBox.Show(ex.Message);}return;}
        if(Directory.Exists(dest)){MessageBox.Show("Ce dossier existe déjà. Aucun fichier remplacé.\n"+dest);return;}
        working=true;action.Enabled=false;shortcut.Enabled=false;info.Text="Installation et vérification du module Discord…";
        string stage=Path.Combine(root,"0405-"+Guid.NewGuid().ToString("N"));
        try{
            var progress=new Progress<int>(v=>bar.Value=v);
            await Task.Run(()=>Extract(stage,progress));
            Directory.Move(stage,dest);done=true;bar.Value=100;action.Text="Ouvrir le multitool";
            info.Text="Installation terminée. Utilise ton propre bot dans Connexions.\n"+dest;
            if(shortcut.Checked)try{Link();}catch{info.Text+="\nRaccourci non créé. Ouvre Pseudo.exe depuis ce dossier.";}
        }catch(Exception ex){info.Text="Installation interrompue. "+ex.Message;shortcut.Enabled=true;bar.Value=0;}
        finally{working=false;action.Enabled=true;}
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==1&&args[0]=="--verify"){
            string path=Path.Combine(Path.GetTempPath(),"Test setup "+Guid.NewGuid().ToString("N"));
            try{Extract(path,null);return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
        Application.EnableVisualStyles();Application.Run(new Setup());return 0;
    }
}
