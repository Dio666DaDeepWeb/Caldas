using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Linq;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Collections.Generic;

namespace Caldas;
internal sealed partial class Launcher {
    [STAThread] public static int Main(string[] args) {
        bool verify=args.Length==1&&args[0]=="--selftest";
        string testPath=Path.Combine(AppContext.BaseDirectory,"check-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        using var mutex=new Mutex(true,verify?Guid.NewGuid().ToString():"Local\\CaldasLauncher1",out var first);
        if(!first) {
            MessageBox.Show("Close the other Caldas window first.\nFecha primeiro a outra janela do Caldas.","Caldas",MessageBoxButton.OK,MessageBoxImage.Information);
            return 1;
        }
        try {
            var app=new Application();
            var model=new Profile(verify?testPath:null);
            var view=new Launcher(model,verify);
            if(verify) {
                view.Check(testPath);
                File.WriteAllText(Path.Combine(testPath,"passed.txt"),"PASS");
                return 0;
            }
            return app.Run(view);
        } catch(Exception e) {
            if(verify){Directory.CreateDirectory(testPath);File.WriteAllText(Path.Combine(testPath,"failed.txt"),e.ToString());}
            else MessageBox.Show(e.Message,"Caldas",MessageBoxButton.OK,MessageBoxImage.Error);
            return 2;
        }
    }
    static IEnumerable<T> Walk<T>(DependencyObject root) where T:DependencyObject {
        if(root is T value)yield return value;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var item in Walk<T>(VisualTreeHelper.GetChild(root,i)))yield return item;
    }
    void Capture(string dir,string name,int w=1150,int h=785) {
        var size=new Size(w,h);
        shell.Measure(size);shell.Arrange(new Rect(size));shell.UpdateLayout();
        var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())dc.DrawRectangle(Paint(BackgroundInk),null,new Rect(size));
        bitmap.Render(visual);bitmap.Render(shell);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var dest=File.Create(Path.Combine(dir,name+".png"));encoder.Save(dest);
    }
    void Check(string dir) {
        static void Assert(bool ok,string key){if(!ok)throw new InvalidOperationException(key);}
        Assert(!p.PT,"English default");
        for(int n=0;n<5;n++){Go(n);Capture(dir,"en-"+n);}
        Walk<ComboBox>(page).First().SelectedIndex=1;
        Assert(p.PT&&new Profile(dir).PT,"Portuguese persistence");
        for(int n=0;n<5;n++){Go(n);Capture(dir,"pt-"+n);}
        Go(1);Capture(dir,"pt-graphics",910,645);
        ((ScrollViewer)page.Content).ScrollToBottom();
        Capture(dir,"pt-pipelines",910,645);
        var modeBox=Walk<ComboBox>(page).Single(x=>AutomationProperties.GetName(x)=="Compilação de pipelines");
        Assert(modeBox.SelectedIndex==0,"priority selected on first run");
        modeBox.SelectedIndex=1;
        Assert(new Profile(dir).Get("pipelineMode")=="classic","classic persisted");
        modeBox.SelectedIndex=0;
        Assert(new Profile(dir).Get("pipelineMode")=="priority","priority persisted");
        Go(4);Capture(dir,"pt-settings");
        Walk<ComboBox>(page).First().SelectedIndex=0;
        Assert(!p.PT&& !new Profile(dir).PT,"English persistence");
        Go(1);Capture(dir,"small-graphics",910,645);
        var original=File.ReadAllText(p.Ini);
        var fps=Walk<ComboBox>(page).First(x=>AutomationProperties.GetName(x)=="Frame rate limit");
        fps.SelectedIndex=4;Assert(p.Pic("frame_rate")=="60","fps 60");
        fps.SelectedIndex=0;Assert(p.Pic("frame_rate")=="default","fps default");
        File.WriteAllText(p.Ini,original);
        string save=Path.Combine(p.Title,"saves");Directory.CreateDirectory(save);
        var marker=Path.Combine(save,"caldas-fixture");
        File.WriteAllText(marker,"A");
        var backup=p.Backup("manual");
        File.WriteAllText(marker,"B");p.Restore(backup);
        Assert(File.ReadAllText(marker)=="A"&&p.Backups().Length==2,"restore and rollback");
        var portable=Path.Combine(dir,"Other computer","data","7952987A");
        var slot=Path.Combine(portable,"saves","user","id","SARC0015~example","v1");
        Directory.CreateDirectory(slot);File.WriteAllText(Path.Combine(slot,"manifest"),"fixture");
        Assert(Profile.FindProfile(Path.Combine(dir,"missing"),Path.Combine(dir,"Other computer"))==portable,"fallback profile");
        Assert(Profile.FindProfile(Path.Combine(portable,"saves"))==portable,"saves subfolder");
        Assert(Profile.FindProfile(Path.Combine(dir,"missing"))==null,"missing profile");
        var keep=Path.Combine(p.Title,"storage","caldas-fixture");
        Directory.CreateDirectory(Path.GetDirectoryName(keep)!);File.WriteAllText(keep,"local");
        p.ImportProgress(portable);
        Assert(File.ReadAllText(keep)=="local" && File.ReadAllText(p.Ini)==original && p.Backups().Length==3,"preserve settings");
        Assert(File.Exists(Path.Combine(slot,"manifest")) && Profile.LastSave(p.Title)!=null,"import from another PC");
        p.Restore(p.Backups().First());Assert(File.ReadAllText(marker)=="A","revert import");
        var dummy=Path.Combine(dir,"fixture.asi");File.WriteAllText(dummy,"not executable");
        p.Install(dummy);Assert(p.Plugins().Single().EndsWith(".off"),"disabled");
        p.ToggleMod(p.Plugins().Single());Assert(p.Plugins().Single().EndsWith(".asi"),"enabled");
        p.ToggleMod(p.Plugins().Single());Assert(!p.On("mods"),"master");
        Go(0);Capture(dir,"small",910,645);
        var launch=p.Command(false);
        Assert(launch.ArgumentList.Contains("--execute")&&launch.Environment["LARP_DATA_DIR"]==p.Data&&launch.Environment["LARP_NO_MODS"]=="1","plan");
        var check=p.Command(true);Assert(!check.ArgumentList.Contains("--execute"),"preflight only");
        foreach(var mode in new[]{"balanced","fast","full"}) {
            p.Set("prepareMode",mode);
            var prep=p.Command(true,true);
            Assert(prep.ArgumentList.SequenceEqual(new[]{"prepare-shaders",p.Game,"--prepare-mode",mode})
                && prep.Environment["LARP_NO_MODS"]=="1" && prep.Environment["LARP_CACHE_DIR"]==p.Cache
                && prep.Environment["LARP_RESOLUTION"]==launch.Environment["LARP_RESOLUTION"],"shader plan "+mode);
        }
        Assert(launch.Environment["CALDAS_LANGUAGE"]=="en"&&launch.Environment["LARP_PERF_OVERLAY"]=="mini"
            &&!launch.Environment.ContainsKey("LARP_SUBRENDER_WORKERS")&&!launch.Environment.ContainsKey("LARP_HIDE_PIPELINE_BANNER"),"default HUD");
        Assert(launch.Environment["CALDAS_PIPELINES"]=="priority" && launch.Environment["LARP_LAZY_PIPELINES"]=="0","play first default");
        foreach(var mode in new[]{"classic","lazy","priority"}) {
            p.Set("pipelineMode",mode);
            var choice=new Profile(dir).Command(false).Environment;
            Assert(choice["CALDAS_PIPELINES"]==mode && choice["LARP_LAZY_PIPELINES"]==(mode=="lazy"?"1":"0"),"pipeline mode "+mode);
            Assert(choice["LARP_RESOLUTION"]==launch.Environment["LARP_RESOLUTION"],"pipeline mode kept resolution");
            Assert(p.Command(true,true).Environment["CALDAS_PIPELINES"]=="classic","offline preparation independent");
        }
        p.Set("lang","pt");p.Set("hudMode","full");p.Set("hudScale","125%");p.Set("showPipelines","0");p.Set("workerMode","6");
        var env=new Profile(dir).Command(false).Environment;
        Assert(env["CALDAS_LANGUAGE"]=="pt"&&env["LARP_PERF_OVERLAY"]=="1"&&env["LARP_PANEL_SCALE"]=="125%"
            &&env["LARP_SUBRENDER_WORKERS"]=="6"&&env["LARP_HIDE_PIPELINE_BANNER"]=="1","custom HUD");
        p.Set("hudMode","off");Assert(p.Command(false).Environment["LARP_PERF_OVERLAY"]=="0","hidden HUD");
        Assert(File.ReadAllText(p.Ini)==original,"HUD must preserve picture settings");
    }
}
