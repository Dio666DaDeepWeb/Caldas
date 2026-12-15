// Caldas launcher, GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shell;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using Microsoft.Win32;


using IOPath=System.IO.Path;

namespace Caldas;
internal sealed partial class Launcher:Window {
    const string BackgroundInk="#0D0D24", Bright="#FBFAFF", Dim="#BCBBDD", PanelFill="#191835", Stroke="#35325C";
    const string Clear="#00000000";
    static SolidColorBrush Paint(string hex) {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;
    }
    readonly Profile p;
    string T(string en,string pt)=>p.T(en,pt);
    int current;
    bool working;
    readonly Grid shell=new();
    readonly ContentControl page=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
    readonly ContentControl status=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch};
    readonly ContentControl menu=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch};
    readonly DispatcherTimer toastTimer=new(){Interval=TimeSpan.FromSeconds(4)};
    readonly BitmapFrame logo;
    bool test;
    static readonly string[] navIcon={"\uE80F","\uE7F4","\uECAA","\uE74E","\uE713"};
    string[] Tabs=>new[]{T("Home","Início"),T("Graphics","Gráficos"),"Mods","Saves",T("Settings","Definições")};
    public Launcher(Profile profile,bool testing) {
        p=profile;test=testing;
        Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/Skin.xaml")});
        Title="Caldas Launcher · 0.8.1";FontFamily=new FontFamily("Segoe UI");FontSize=14;
        Background=Paint(BackgroundInk);Foreground=Paint(Bright);
        Width=Math.Min(1150,SystemParameters.WorkArea.Width-36);
        Height=Math.Min(785,SystemParameters.WorkArea.Height-30);
        MinWidth=Math.Min(900,Width);MinHeight=Math.Min(635,Height);
        WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome {CaptionHeight=0,ResizeBorderThickness=new Thickness(6),CornerRadius=new CornerRadius(0),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
        WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        var icons=new IconBitmapDecoder(new Uri("pack://application:,,,/Mark.ico"),BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        logo=icons.Frames.MaxBy(frame=>frame.PixelWidth)!;
        Icon=logo;
        shell.RowDefinitions.Add(new RowDefinition{Height=new GridLength(68)});
        shell.RowDefinitions.Add(new RowDefinition());
        shell.RowDefinitions.Add(new RowDefinition{Height=new GridLength(46)});
        shell.Children.Add(menu);Grid.SetRow(page,1);Grid.SetRow(status,2);
        shell.Children.Add(page);shell.Children.Add(status);Content=shell;
        toastTimer.Tick+=(_,_)=>{toastTimer.Stop();Footer();};
        Closing+=(_,e)=>{if(working){e.Cancel=true;WindowState=WindowState.Minimized;}};
        StateChanged+=(_,_)=>shell.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);
        PreviewKeyDown+=(_,e)=>{
            if(working)return;
            if(e.Key==Key.Escape&&current!=0)Go(0);
            if(e.Key==Key.F5)Go(current);
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key>=Key.D1&&e.Key<=Key.D5)Go(e.Key-Key.D1);
        };
        Go(0);
    }
    static TextBlock Text(string text,double size=14,string color=Bright,bool bold=false) =>
        new(){Text=text,FontSize=size,Foreground=Paint(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    static TextBlock IconText(string glyph,double size=17,string color=Bright) {
        var x=Text(glyph,size,color);x.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return x;
    }
    static StackPanel Stack(params UIElement[] children) {
        var s=new StackPanel();foreach(var c in children)s.Children.Add(c);return s;
    }
    static StackPanel Line(params UIElement[] children){
        var s=Stack(children);s.Orientation=Orientation.Horizontal;s.VerticalAlignment=VerticalAlignment.Center;return s;
    }
    static Border Gap(double x,double y=0)=>new(){Width=x,Height=y};
    static Border Box(UIElement child,string bg=PanelFill,double radius=12,double pad=0,string border=Stroke) =>
        new(){Background=Paint(bg),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),BorderThickness=new Thickness(border==Clear?0:1),BorderBrush=Paint(border),Child=child};
    static Grid Pair(FrameworkElement left,FrameworkElement right) {
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        Grid.SetColumn(right,1);grid.Children.Add(left);grid.Children.Add(right);return grid;
    }
    static void Label(DependencyObject el,string text)=>AutomationProperties.SetName(el,text);
    void Safe(Action a) {
        try{a();}catch(Exception ex){if(test)throw;MessageBox.Show(this,ex.Message,"Caldas",MessageBoxButton.OK,MessageBoxImage.Warning);Go(current);}
    }
    Button Btn(object content,Action click,string bg="#25234A",string border="#4B4677",double pad=16) {
        var b=new Button{Content=content,Background=Paint(bg),BorderBrush=Paint(border),Padding=new Thickness(pad,10,pad,10)};
        b.Click+=(_,_)=>Safe(click);return b;
    }
    Button ActionBtn(string text,string glyph,Action click,bool primary=false) {
        var tone=primary?"#230F2C":Bright;
        var b=Btn(Line(IconText(glyph,16,tone),Gap(9),Text(text,14,tone,true)),click,primary?Pink:"#262346",primary?Clear:"#514975");
        if(primary)b.Background=Fade("#FF88D1","#FF60A8");
        Label(b,text);return b;
    }
    void Header() {
        var grid=new Grid{Margin=new Thickness(24,0,14,0),Background=Brushes.Transparent};
        grid.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2)Maximize();else if(e.LeftButton==MouseButtonState.Pressed)DragMove();};
        var brand=Text("CALDAS",23,Bright,true);brand.FontFamily=new FontFamily("Segoe UI Black");brand.FontStyle=FontStyles.Italic;
        var mark=new Image{Source=logo,Width=40,Height=40};
        RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
        var logotype=Line(mark,Gap(8),brand);
        logotype.HorizontalAlignment=HorizontalAlignment.Left;grid.Children.Add(logotype);
        var tabs=Line();tabs.HorizontalAlignment=HorizontalAlignment.Center;tabs.Margin=new Thickness(34,0,0,0);
        for(int i=0;i<5;i++){
            int n=i;var col=n==current?Aqua:Dim;
            var tab=Btn(Line(IconText(navIcon[n],16,col),Gap(8),Text(Tabs[n],14,n==current?Bright:Dim,true)),()=>{if(!working)Go(n);},Clear,Clear,Width<1030?9:15);
            Label(tab,Tabs[n]);tab.Height=44;
            if(n==current)tab.Background=Fade("#34204B","#212044");
            var slot=new Grid{Height=68};slot.Children.Add(tab);
            if(n==current)slot.Children.Add(new Border{Background=Spectrum(),VerticalAlignment=VerticalAlignment.Bottom,Height=3,CornerRadius=new CornerRadius(2),Margin=new Thickness(14,0,14,0)});
            tabs.Children.Add(slot);
        }
        grid.Children.Add(tabs);
        Button ControlButton(string glyph,string name,Action a) {
            var b=Btn(IconText(glyph,12,Dim),a,Clear,Clear,10);b.ToolTip=name;b.Width=36;b.Height=36;Label(b,name);return b;
        }
        var controls=Line(ControlButton("\uE921",T("Minimize","Minimizar"),()=>WindowState=WindowState.Minimized),
            ControlButton("\uE922",T("Maximize or restore","Maximizar ou restaurar"),Maximize),
            ControlButton("\uE8BB",T("Close","Fechar"),Close));
        controls.HorizontalAlignment=HorizontalAlignment.Right;
        grid.Children.Add(controls);
        menu.Content=new Border{Background=Fade("#201537","#11132F"),Child=grid,BorderBrush=Paint(Stroke),BorderThickness=new Thickness(0,0,0,1)};
    }
    void Maximize()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    void Footer(string message="") {
        var ok=message.Length>0||p.Problems().Length==0;
        var msg=message.Length>0?message:working?T("Session in progress","Sessão em curso"):ok?T("Ready to play","Pronto para jogar"):T("Check your installation in Settings","Verifica a instalação nas Definições");
        var dot=Box(Gap(8,8),message.Length>0?Pink:ok?Aqua:"#FFE185",5,0,Clear);
        dot.VerticalAlignment=VerticalAlignment.Center;
        var footer=Pair(Line(dot,Gap(10),Text(msg,13,Dim)),Line(Text("CALDAS",11,Dim,true),Gap(9),Text("0.8.1",12,Aqua),Gap(16),Text("·",16,Dim),Gap(16),IconText("\uE774",14,Violet),Gap(7),Text(p.PT?"PT":"EN",12,Dim,true)));
        footer.Margin=new Thickness(32,0,32,0);
        status.Content=new Border{BorderBrush=Paint(Stroke),BorderThickness=new Thickness(0,1,0,0),Child=footer};
    }
    void Toast(string message) {Footer(message);toastTimer.Stop();toastTimer.Start();}
    void Go(int section) {
        current=section;toastTimer.Stop();Header();Footer();
        if(section==0){page.Content=Home();return;}
        var body=new StackPanel{Margin=new Thickness(34,24,27,26)};
        var note=section switch {
            1=>T("Changes are saved automatically for your next launch.","As alterações são guardadas para o próximo arranque."),
            2=>T("Manage native plugins for your Caldas profile.","Gere os plugins nativos do perfil Caldas."),
            3=>T("Your Caldas progress is separate from the original VODKA profile.","O progresso do Caldas fica separado do perfil VODKA original."),
            _=>T("Choose your language, folders and startup preferences.","Escolhe o idioma, as pastas e as preferências de arranque.")};
        var launchBtn=ActionBtn(T("Play","Jogar"),"\uE768",()=>Launch(false),true);launchBtn.Height=43;launchBtn.VerticalAlignment=VerticalAlignment.Center;
        var icon=Box(IconText(navIcon[section],22,Aqua),"#28204A",12,14,"#554581");
        icon.VerticalAlignment=VerticalAlignment.Center;
        var top=Pair(Line(icon,Gap(16),Stack(Text(Tabs[section],28,Bright,true),Gap(0,4),Text(note,14,Dim))),
            launchBtn);
        top.Margin=new Thickness(0,0,0,20);body.Children.Add(top);
        switch(section){case 1:GraphicsPage(body);break;case 2:ModsPage(body);break;case 3:SavesPage(body);break;case 4:SettingsPage(body);break;}
        page.Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,0,5,0)};
    }
    static BitmapImage? LocalArt(string game,string name,int width) {
        if(!IOPath.IsPathFullyQualified(game))return null;
        try {
            var path=IOPath.Combine(game,name);
            if(!File.Exists(path)||new FileInfo(path).Length>32*1024*1024)return null;
            using var input=File.OpenRead(path);
            var img=new BitmapImage();
            img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
            img.StreamSource=input;img.DecodePixelWidth=width;img.EndInit();img.Freeze();return img;
        } catch(Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or FormatException or ArgumentException) {return null;}
    }
    FrameworkElement Home(string? previewFolder=null) {
        var artFolder=previewFolder??p.Game;
        var g=new Grid();
        g.RowDefinitions.Add(new RowDefinition());
        g.RowDefinitions.Add(new RowDefinition{Height=new GridLength(110)});
        var art=p.On("nightCover")?null:LocalArt(artFolder,"xbs_splash.png",1920);
        if(art!=null) {
            var cover=new Border{Background=new ImageBrush(art){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Top}};
            RenderOptions.SetBitmapScalingMode(cover,BitmapScalingMode.HighQuality);
            // Keep the faces at the top and the logo visible on wide displays.
            var stage=new Grid{Background=Fade("#231239","#111532"),ClipToBounds=true};
            stage.SizeChanged+=(_,_)=>cover.MaxWidth=stage.ActualHeight*2.15;
            stage.Children.Add(cover);
            g.Children.Add(stage);
        } else {
            g.Children.Add(new Border{Background=Coast.Value});
            if(p.Problems().Length!=0) {
                var title=Stack(Text(T("Choose your game folder","Escolhe a pasta do jogo"),25,Bright,true),
                    Gap(0,20),ActionBtn(T("Open settings","Abrir definições"),"\uE713",()=>Go(4)));
                title.HorizontalAlignment=HorizontalAlignment.Left;
                title.VerticalAlignment=VerticalAlignment.Center;
                title.Margin=new Thickness(54,0,0,27);
                g.Children.Add(title);
            }
        }
        var fade=new Border{Background=Fade("#000D0D24","#A00D0D24",true),Height=72,
            VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false};
        g.Children.Add(fade);
        var deckBar=new Border{Background=Fade("#24183D","#121637")};
        Grid.SetRow(deckBar,1);g.Children.Add(deckBar);
        var horizon=new Border{Background=Spectrum(),Height=2,VerticalAlignment=VerticalAlignment.Top};
        Grid.SetRow(horizon,1);g.Children.Add(horizon);
        var play=ActionBtn(T("Play","Jogar"),"\uE768",()=>Launch(false),true);
        play.Width=165;play.Height=48;
        var check=ActionBtn(T("Verify","Verificar"),"\uE9D5",()=>Launch(true));
        check.Height=48;
        var latest=LastSave();
        var last=latest.HasValue?T("Last save  ","Último save  ")+latest.Value.ToString("dd/MM  HH:mm"):T("No save data","Sem progresso");
        var profile=p.Get("console")=="series-x"?"Series X":"Series S";
        var details=Line(IconText("\uE7F4",14,Aqua),Gap(7),Text(p.Get("resolution").Replace("x"," × "),13,Dim),
            Gap(17),IconText("\uE7FC",15,Violet),Gap(7),Text(profile,13,Dim),
            Gap(17),IconText("\uE74E",14,Pink),Gap(7),Text(last,13,Dim));
        var info=Stack(Text("Grand Theft Auto VI",24,Bright,true),Gap(0,8),details);
        info.VerticalAlignment=VerticalAlignment.Center;
        var box=Line();
        var tile=art!=null?null:LocalArt(artFolder,"xbs_logo_150.png",120);
        if(tile!=null){box.Children.Add(new Image{Source=tile,Height=60,Width=60});box.Children.Add(Gap(17));}
        box.Children.Add(info);
        var bar=Pair(box,Line(check,Gap(12),play));
        bar.Margin=new Thickness(32,0,32,0);Grid.SetRow(bar,1);g.Children.Add(bar);
        return g;
    }
    string ChoiceName(string key)=>key switch{
        "mini"=>T("Compact","Compacto"),"auto"=>T("Automatic","Automático"),
        "en"=>"English","pt"=>"Português","default"=>T("Default","Predefinição"),
        "series-s"=>"Series S","series-x"=>"Series X","off"=>T("Off","Desligado"),"on"=>T("On","Ligado"),
        "dlss"=>"NVIDIA DLSS","fsr"=>"AMD FSR","xess"=>"Intel XeSS","boost"=>"Boost",
        "borderless"=>T("Borderless","Sem margens"),"windowed"=>T("Windowed","Janela"),
        "native"=>T("Native","Nativo"),"quality"=>T("Quality","Qualidade"),"ultra quality"=>T("Ultra quality","Ultra qualidade"),
        "performance"=>T("Performance","Desempenho"),"balanced"=>T("Balanced","Equilibrado"),
        "ultra performance"=>T("Ultra performance","Ultra desempenho"),
        "fast"=>T("Fast","Rápido"),"full"=>T("Full","Completo"),"1 level down"=>T("One level down","Menos um nível"),"2 levels down"=>T("Two levels down","Menos dois níveis"),
        "2x"=>"2×","3x"=>"3×","4x"=>"4×",_=>key.Replace("x"," × ")};
    StackPanel Group(StackPanel body,string title) {
        var heading=Text(title.ToUpperInvariant(),12,Pink,true);heading.Margin=new Thickness(1,6,0,9);body.Children.Add(heading);
        var s=Stack();var box=Box(s,PanelFill,11,0);
        box.Margin=new Thickness(0,0,0,18);body.Children.Add(box);return s;
    }
    void Row(StackPanel group,string title,FrameworkElement action,string? desc=null) {
        var caption=Stack(Text(title,15,Bright,true));caption.VerticalAlignment=VerticalAlignment.Center;
        caption.Margin=new Thickness(0,0,22,0);
        if(!string.IsNullOrEmpty(desc)) {
            var info=Text(desc,13,Dim);info.Margin=new Thickness(0,4,0,0);info.ToolTip=desc;
            if(desc.Length>72&&!desc.Contains('\\'))info.TextWrapping=TextWrapping.Wrap;
            caption.Children.Add(info);
        }
        action.VerticalAlignment=VerticalAlignment.Center;
        var grid=Pair(caption,action);grid.MinHeight=36;
        group.Children.Add(new Border{Child=grid,Padding=new Thickness(19,10,19,10),BorderBrush=Paint(Stroke),BorderThickness=new Thickness(0,group.Children.Count==0?0:1,0,0)});
    }
    void Select(StackPanel group,string label,string key,string list,bool picture=false,string? note=null) {
        var values=(picture?"default|"+list:list).Split('|').ToList();
        string value=picture?p.Pic(key):p.Get(key);
        if(!values.Contains(value))values.Add(value);
        var box=new ComboBox{ItemsSource=values.Select(ChoiceName).ToArray(),SelectedIndex=values.IndexOf(value)};
        Label(box,label);
        box.SelectionChanged+=(_,_)=>Safe(()=>{
            if(box.SelectedIndex<0)return;
            var v=values[box.SelectedIndex];
            if(picture)p.Picture(key,v);else p.Set(key,v);
            if(key=="lang")Go(4);
            Toast(T("Changes saved","Alterações guardadas"));
        });
        Row(group,label,box,note);
    }
    void Switch(StackPanel s,string label,string key,string? desc=null) {
        var toggle=new CheckBox{IsChecked=p.On(key)};Label(toggle,label);
        toggle.Click+=(_,_)=>Safe(()=>{
            if(key=="mods"&&toggle.IsChecked==true&&!Ask(T("Enabled plugins will run with your Windows account. Only use files you trust. Continue?","Os plugins ativos serão executados com a tua conta do Windows. Usa apenas ficheiros de confiança. Continuar?"))) {
                toggle.IsChecked=false;return;
            }
            p.Set(key,toggle.IsChecked==true?"1":"0");Toast(T("Changes saved","Alterações guardadas"));
        });
        Row(s,label,toggle,desc);
    }
    void GraphicsPage(StackPanel body) {
        var display=Group(body,T("Display","Ecrã"));
        Select(display,T("Console profile","Perfil da consola"),"console","series-s|series-x");
        Select(display,T("Resolution","Resolução"),"resolution","1280x720|1280x800|1664x936|1680x1050|1920x1080|1920x1200|2560x1440|2560x1600|3440x1440|3840x2160|3840x2400");
        Select(display,T("Window mode","Modo de janela"),"display_mode","borderless|windowed",true);
        Select(display,T("Frame rate limit","Limite de FPS"),"frame_rate","20|30|40|60",true,T("Rendered frames before frame generation.","Fotogramas renderizados antes da geração adicional."));
        Switch(display,T("Vertical sync","Sincronização vertical"),"vsync");
        Select(display,"HDR10","hdr","off|on",true);
        var scale=Group(body,T("Upscaling and latency","Ampliação e latência"));
        Select(scale,T("Upscaler","Método de ampliação"),"upscaler","dlss|fsr|xess|off",true);
        Select(scale,T("Upscaling mode","Modo de ampliação"),"upscaler_mode","native|ultra quality|quality|balanced|performance|ultra performance",true);
        Select(scale,T("Frame generator","Gerador de fotogramas"),"frame_generator","dlss|fsr|xess",true);
        Select(scale,T("Frame generation","Geração de fotogramas"),"frame_generation","off|2x|3x|4x",true,T("Use 2× with FSR or XeSS on NVIDIA.","Usa 2× com FSR ou XeSS em placas NVIDIA."));
        Select(scale,"NVIDIA Reflex","reflex","off|on|boost",true);
        bool warpDll = new[]{"dlss","streamline"}.Any(dir=>File.Exists(Path.Combine(p.Lib,dir,"nvngx_latewarp.dll")));
        Select(scale,"Reflex 2 Frame Warp","frame_warp","off|on",true,warpDll
            ?T("Experimental. Requires RTX and an upscaler. Supports DLSS frame generation.",
               "Experimental. Requer RTX e ampliação. Compatível com geração de fotogramas DLSS.")
            :T("Optional. Install Reflex 2 Frame Warp in VODKA → System → Get Runtimes before enabling it.",
               "Opcional. Antes de ativar, instala o Reflex 2 Frame Warp no VODKA em System → Get Runtimes."));
        Select(scale,T("Frame Warp reach (°)","Alcance do Frame Warp (°)"),"frame_warp_reach","1.0|1.5|1.9|2.5|3.0|4.0",true,
            T("Above 1.9°, edges may blur.","Acima de 1,9°, as margens podem ficar desfocadas."));
        Select(scale,T("DLSS preset","Modelo DLSS"),"dlssPreset","default|K|M");
        Select(scale,T("Sharpening","Nitidez"),"upscaler_sharpening","off|0.1|0.2|0.3|0.4|0.5|0.6|0.7|0.8|0.9|1",true);
        var world=Group(body,T("World and effects","Mundo e efeitos"));
        Select(world,T("Texture detail","Detalhe das texturas"),"texture_detail","full|1 level down|2 levels down",true);
        Select(world,T("Draw distance","Distância de detalhe"),"draw_scale","20%|30%|40%|50%|60%|70%|80%|90%|100%|125%|150%",true);
        const string density="0%|10%|25%|40%|50%|65%|75%|85%|100%|125%|150%";
        Select(world,T("Pedestrian density","Densidade de peões"),"crowd_density",density,true);
        Select(world,T("Traffic density","Densidade do trânsito"),"traffic_density",density,true);
        Select(world,T("Motion blur","Desfoque de movimento"),"motion_blur","off|on",true);
        Select(world,T("Depth of field","Profundidade de campo"),"depth_of_field","off|on",true);
        Select(world,T("Rain correction","Correção da chuva"),"rain_fix","off|on",true,
            T("Use rainy weather presets outside missions and cutscenes.",
              "Ajusta os períodos de chuva fora das missões e das cinemáticas."));
        Select(world,T("Heat haze","Distorção de calor"),"heat_haze","off|on",true);
        var gpu=Group(body,T("Caldas optimizations","Otimizações Caldas"));
        Switch(gpu,T("Reuse texture memory","Reutilizar memória de texturas"),"gaps",T("Place textures in compatible free space before allocating new blocks.","Usa espaço livre compatível antes de pedir mais blocos à placa gráfica."));
        Switch(gpu,T("Per-thread cache","Cache por thread"),"tls",T("Reuse recent texture size and alignment queries.","Reutiliza consultas recentes de tamanho e alinhamento."));
        Switch(gpu,T("Batch graphics commands","Agrupar comandos gráficos"),"caldasBatch",T("Optional. Leave off to use direct command translation.","Opcional. Deixa desligado para usar a tradução direta de comandos."));
        Select(gpu,T("Rendering workers","Threads de renderização"),"caldasWorkers","auto|5|6|7|8",false,
            T("Auto adapts to the CPU and leaves room for translation threads.",
              "O modo automático ajusta a carga ao CPU e reserva capacidade para a tradução."));
        Switch(gpu,T("Lazy pipeline compilation","Compilação a pedido"),"lazyPipelines",T("Shorter startup may cause stutter in new areas.","O arranque mais rápido pode causar pausas ao visitar novas zonas."));
    }
    bool Ask(string text)=>MessageBox.Show(this,text,"Caldas",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    static void Open(string path)=>Process.Start(new ProcessStartInfo("explorer.exe"){UseShellExecute=false,ArgumentList={path}});
    void ModsPage(StackPanel body) {
        var g=Group(body,T("Native plugins","Plugins nativos"));
        Switch(g,T("Load mods on launch","Carregar mods ao arrancar"),"mods",T("Only enable trusted DLL and ASI files. New imports start disabled.","Ativa apenas DLL e ASI de confiança. Novos ficheiros ficam desativados."));
        var import=ActionBtn(T("Import mod","Importar mod"),"\uE710",()=>{
            var d=new OpenFileDialog{Filter="DLL, ASI|*.dll;*.asi",CheckFileExists=true};
            if(d.ShowDialog(this)==true){p.Install(d.FileName);Go(2);Toast(T("Imported and disabled","Importado e desativado"));}
        },true);
        var open=ActionBtn(T("Open folder","Abrir pasta"),"\uE8B7",()=>Open(p.Mods));
        Row(g,T("Mod library","Biblioteca de mods"),Line(open,Gap(9),import),p.Mods);
        var files=p.Plugins();var list=Group(body,T("Installed","Instalados")+"   /   "+files.Length);
        if(files.Length==0)Row(list,T("No mods installed","Sem mods instalados"),IconText("\uECAA",24,Dim),T("Import a plugin above. F5 refreshes this list.","Importa um plugin acima. F5 atualiza a lista."));
        foreach(var f in files) {
            var off=Profile.Disabled(f);var name=IOPath.GetFileName(off?f[..^4]:f);
            var sw=new CheckBox{IsChecked=!off};Label(sw,name);
            sw.Click+=(_,_)=>Safe(()=>{
                if(off&&!Ask(T("Allow this plugin to run when mods are enabled?","Permitir a execução deste plugin quando os mods estiverem ativos?")+"\n"+name)){sw.IsChecked=false;return;}
                p.ToggleMod(f);Toast(T("Plugin selection saved","Seleção guardada"));Go(2);
            });
            Row(list,name,sw,((new FileInfo(f).Length+1023)/1024)+" KiB");
        }
    }
    DateTime? LastSave()=>Profile.LastSave(p.Title);
    void Import(string path) {
        var source=Profile.FindProfile(path);
        if(source==null)throw new IOException(T("Select the data folder containing GTA VI saves.","Escolhe a pasta de dados com os saves de GTA VI."));
        string Format(DateTime? t)=>t?.ToString("dd/MM/yyyy  HH:mm")??"—";
        var existing=LastSave();
        var incoming=Profile.LastSave(source);
        var warn=existing>incoming?T("Your current save is newer.\n","O teu save atual é mais recente.\n"):"";
        if(!Ask(warn+T("Replace your local saves? A backup will be kept.","Substituir os saves locais? Será guardada uma cópia.")+
            "\n\nCaldas    "+Format(existing)+"\n"+T("Import    ","Importar    ")+Format(incoming)+"\n"+source))return;
        p.ImportProgress(source);Go(3);Toast(T("Saves imported","Saves importados"));
    }
    void SavesPage(StackPanel body) {
        var group=Group(body,T("Active profile","Perfil ativo"));
        var latest=LastSave();
        Row(group,T("Caldas progress","Progresso Caldas"),Line(ActionBtn(T("Open folder","Abrir pasta"),"\uE8B7",()=>Open(p.Title)),Gap(8),
            ActionBtn(T("Back up now","Criar cópia"),"\uE74E",()=>{p.Backup("manual");Go(3);Toast(T("Backup created","Cópia guardada"));},true)),
            latest.HasValue?T("Last save  ·  ","Último save  ·  ")+latest.Value.ToString("dd/MM/yyyy  HH:mm"):T("No game save found","Nenhum save encontrado"));
        Switch(group,T("Automatic backup","Cópia automática"),"autoBackup",T("Keep a snapshot before each game session.","Guarda uma cópia antes de cada sessão."));
        var imports=Group(body,T("Import progress","Importar progresso"));
        var available=Profile.LastSave(p.Original);
        var importBtn=ActionBtn(T("Import saves","Importar saves"),"\uE8B5",()=>Import(p.Original));
        importBtn.IsEnabled=available.HasValue;
        Row(imports,T("Detected profile","Perfil detetado"),importBtn,
            available.HasValue?"VODKA    ·    "+available.Value.ToString("dd/MM/yyyy  HH:mm"):T("No local profile found.","Não foi encontrado um perfil local."));
        Row(imports,T("Another folder","Outra pasta"),ActionBtn(T("Browse","Escolher"),"\uE8B7",()=>{
            var picker=new OpenFolderDialog{Title=T("Select data, 7952987A or saves","Seleciona data, 7952987A ou saves")};
            if(picker.ShowDialog(this)==true)Import(picker.FolderName);
        }),T("Choose a local data folder or a copy from another PC.","Seleciona a pasta de dados local ou uma cópia de outro PC."));
        var copies=p.Backups();var list=Group(body,T("Backup history","Histórico de cópias")+"   /   "+copies.Length);
        Row(list,T("Local backups","Cópias locais"),ActionBtn(T("Open folder","Abrir pasta"),"\uE8B7",()=>Open(p.Snapshots)),p.Snapshots);
        foreach(var file in copies) {
            var path=file;
            var kind=file.EndsWith("_manual")?T("Manual backup","Cópia manual"):file.EndsWith("_auto")?T("Before launch","Antes de jogar"):T("Before restore","Antes da reposição");
            Row(list,Directory.GetLastWriteTime(path).ToString("dd/MM/yyyy   HH:mm:ss"),ActionBtn(T("Restore","Repor"),"\uE777",()=>Restore(path)),kind);
        }
    }
    void Restore(string path) {
        if(!Ask(T("Replace Caldas progress with this copy? Your current progress will be backed up first. Graphics stay unchanged.","Substituir o progresso do Caldas por esta cópia? O progresso atual ficará guardado. Os gráficos mantêm-se.")))return;
        p.Restore(path);Go(3);Toast(T("Progress restored","Progresso reposto"));
    }
    void SettingsPage(StackPanel body) {
        var group=Group(body,T("Launcher","Lançador"));
        Select(group,T("Language","Idioma"),"lang","en|pt",false,T("Applies to the launcher, F9 and pipeline progress.","Aplica-se ao lançador, ao F9 e à compilação de pipelines."));
        Switch(group,T("Caldas night cover","Capa noturna do Caldas"),"nightCover",
            T("Use the neon skyline on Home even when the game cover is available.","Mostra a cidade néon no Início mesmo quando há capa do jogo."));
        Switch(group,T("Minimize while playing","Minimizar durante o jogo"),"autoMinimize");
        Switch(group,T("Skip intro videos","Saltar vídeos de introdução"),"skipIntro");
        var hud=Group(body,T("In-game display","Painéis no jogo"));
        Select(hud,T("F9 at launch","F9 ao iniciar"),"hudMode","off|mini|full",false,
            T("Press F9 to cycle through compact, full and off.","Usa F9 para alternar entre compacto, completo e desligado."));
        Select(hud,T("F9 size","Tamanho do F9"),"hudScale","default|75%|100%|125%|150%|175%|200%");
        Switch(hud,T("Pipeline progress","Progresso dos pipelines"),"showPipelines",
            T("Show the current batch and how many are left.","Mostra o lote atual e quantos faltam compilar."));
        var shaders=Group(body,T("Shader preparation","Preparação de shaders"));
        Select(shaders,T("Preparation mode","Modo de preparação"),"prepareMode","fast|balanced|full",false,
            T("Balanced uses the current graphics profile. Full takes longer.","O modo equilibrado usa o perfil gráfico atual. O completo demora mais."));
        Row(shaders,T("Shader cache","Cache de shaders"),ActionBtn(T("Prepare shaders","Preparar shaders"),"\uE945",()=>Launch(true,true)),
            T("Build the cache before playing. This may take several minutes.","Cria a cache antes de jogar. Pode demorar alguns minutos."));
        var locations=Group(body,T("Installation","Instalação"));
        void Location(string title,string key,string filename) {
            Row(locations,title,ActionBtn(T("Browse","Escolher"),"\uE8B7",()=>{
                var picker=new OpenFolderDialog{Title=title};
                if(Directory.Exists(p.Get(key)))picker.InitialDirectory=p.Get(key);
                if(picker.ShowDialog(this)!=true)return;
                if(!File.Exists(IOPath.Combine(picker.FolderName,filename)))throw new IOException(T("The folder must contain ","A pasta deve conter ")+filename);
                p.Set(key,picker.FolderName);Go(4);
            }),p.Get(key)==""?T("Choose a folder","Seleciona uma pasta"):p.Get(key));
        }
        Location(T("Game folder","Pasta do jogo"),"game","game_scarlett_master.exe");
        Location(T("VODKA runtime libraries","Bibliotecas VODKA"),"lib",@"D3D12\D3D12Core.dll");
        var issues=p.Problems();
        Row(locations,T("Installation check","Verificação da instalação"),ActionBtn(T("Verify","Verificar"),"\uE9D5",()=>Launch(true)),
            issues.Length>0?string.Join("  ·  ",issues):T("Checks module loading without starting the game.","Verifica o carregamento de módulos sem iniciar o jogo."));
        var tools=Group(body,T("Diagnostics","Diagnóstico"));
        Row(tools,T("Session logs","Registos das sessões"),ActionBtn(T("Open logs","Abrir registos"),"\uE838",()=>Open(p.Logs)),p.Logs);
        Row(tools,T("Caldas profile","Perfil Caldas"),ActionBtn(T("Open folder","Abrir pasta"),"\uE8B7",()=>Open(p.Root)),p.Root);
    }
    async void Launch(bool verify,bool prepare=false) {
        if(working||test)return;
        var issues=p.Problems();
        if(issues.Length>0){Go(4);MessageBox.Show(this,string.Join("\n",issues),T("Check your setup","Verifica a configuração"));return;}
        if(Profile.Playing()){Toast(T("Close the game first","Fecha primeiro o jogo"));return;}
        working=true;toastTimer.Stop();page.IsEnabled=false;
        string preparing=T("Preparing shaders… ","A preparar shaders… ");
        var progress=new Progress<string>(count=>{if(working&&prepare)Footer(preparing+count);});
        Footer(prepare?preparing:verify?T("Checking modules…","A verificar módulos…"):T("Playing  ·  Close the game to edit this profile","A jogar  ·  Fecha o jogo para editar o perfil"));
        try {
            if(!verify&&p.On("autoMinimize")) {
                WindowState=WindowState.Minimized;
                if(current==0)page.Content=null; // Release the decoded cover during play.
            }
            string counts=await Task.Run(()=>p.Run(verify,prepare,progress));
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            working=false;Go(current);Toast(prepare?T("Shaders prepared  ·  ","Shaders preparados  ·  ")+counts:verify?T("Module check passed","Módulos verificados"):T("Session ended","Sessão terminada"));
        } catch(Exception ex) {
            WindowState=WindowState.Normal;
            if(page.Content==null)Go(current);
            MessageBox.Show(this,ex.Message,"Caldas",MessageBoxButton.OK,MessageBoxImage.Warning);
        } finally {working=false;page.IsEnabled=true;if(!toastTimer.IsEnabled)Footer();}
    }
}
