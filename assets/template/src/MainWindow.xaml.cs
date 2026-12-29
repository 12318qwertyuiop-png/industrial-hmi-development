using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PlantApp;
public partial class MainWindow : Window
{
    readonly Simulator sim; readonly Session session;
    readonly Journal journal;
    readonly List<double> samples=new();
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly List<Button> units=new();
    Config C=>sim.C;
    string FaultName=>C.Pump?"低液位":"缺料";
    string Unit=>C.Pump?"MPa":"瓶/min";
    public MainWindow(Config c,Journal db,Session context)
    {
        InitializeComponent();
        journal=db; session=context; sim=context.Sim;
        if(db.Last() is double old && old>0 && old<=c.Limit) sim.Set(old);
        Title=Heading.Text=c.Title;
        Entry.Text=sim.Target.ToString();
        Spec.Text=(c.Pump?"目标压力":"目标节拍")+"   (0, "+c.Limit+"] "+Unit;
        Scale.Text=$"0 – {c.Limit} {Unit}     /     最近 60 秒     /     每秒采样";
        for(int i=0;i<c.Units.Length;i++){
            int index=i;
            var button=new Button();
            button.Click+=(_,_)=>{if(sim.Auto||sim.Alarm)return;sim.Toggle(index);Record(c.Units[index]+(sim.Running[index]?" 启动":" 停止"));};
            units.Add(button); Devices.Children.Add(button);
        }
        Mode.Click+=(_,_)=>{sim.Mode();Record(sim.Auto?"切换自动，已停机":"切换手动，已停机");};
        Start.Click+=(_,_)=>{sim.All(true);Record(sim.Alarm?"联锁拒绝启动":"全部启动");};
        Stop.Click+=(_,_)=>{sim.All(false);Record("全部停止");};
        Apply.Click+=(_,_)=>{
            if(!double.TryParse(Entry.Text,out var v)||!(v>0 && v<=C.Limit)){Hint.Text="设定超出范围";return;}
            sim.Set(v);Record($"设定 {v:G10} {Unit}");
        };
        Fault.Click+=(_,_)=>{sim.Fault();Record(FaultName+(sim.Alarm?"触发，停机":"恢复，等待启动"));};
        Confirm.Click+=(_,_)=>{sim.Confirm();Record("已确认 "+FaultName);};
        timer.Tick+=(_,_)=>Advance();
        Closed+=(_,_)=>timer.Stop();
        Record("新仿真会话，初始停机");
    }
    void Record(string message)
    {
        session.Record(message);
        Events.ItemsSource=journal.Recent();
        Hint.Text=message;
        Refresh();
    }
    void Advance()
    {
        session.Advance();samples.Add(sim.Value);
        if(samples.Count>60)samples.RemoveAt(0);
        Refresh();
    }
    void Refresh()
    {
        var s=sim.Read();
        State.Text=(sim.Auto?"自动":"手动")+"   /   "+s.Stage+(C.Pump?"":"   ·   完成 "+s.Products+" 瓶");
        Warning.Text=sim.Alarm?FaultName+(sim.Ack?" · 已确认，仍联锁":" · 未确认"):"无活动报警";
        Mode.Content=sim.Auto?"切换手动":"切换自动";
        Fault.Content=sim.Alarm?"恢复条件":"模拟"+FaultName;
        Start.IsEnabled=!sim.Alarm; Confirm.IsEnabled=sim.Alarm&&!sim.Ack;
        for(int i=0;i<units.Count;i++){
            units[i].Content=C.Units[i]+"  ·  "+s.States[i];
            units[i].IsHitTestVisible=!sim.Auto&&!sim.Alarm; units[i].Focusable=units[i].IsHitTestVisible; units[i].Background=s.States[i]=="运行"?Brushes.Turquoise:Brushes.LightSteelBlue;
        }
        Metric.Text=(C.Pump?"":"运行节拍  ")+$"{s.Value:0.###} {Unit}   /   目标 {sim.Target:G10}";
        Trend.Points=new PointCollection(samples.Select((v,i)=>new Point(i*Chart.ActualWidth/59,
            Math.Max(0,Chart.ActualHeight-4)*(1-v/C.Limit)+2)));
    }
    // 在隔离数据库中走真实按钮事件，保存窗口渲染供人工检查。
    public void Audit(string path)
    {
        void Click(Button b){if(!b.IsEnabled)throw new Exception("不可用 "+b.Content);b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
        Click(Mode);Click(units[0]);if(!sim.Running[0])throw new Exception("手动");
        Click(Mode);Click(Start);Click(Fault);Click(Confirm);
        if(Start.IsEnabled||!sim.Ack||sim.Running.Any(x=>x))throw new Exception("联锁");
        Click(Fault);if(sim.Running.Any(x=>x))throw new Exception("自动重启");
        Entry.Text="0";Click(Apply);if(Hint.Text!="设定超出范围")throw new Exception("越界");
        Entry.Text=(C.Limit*.6).ToString(); Click(Apply);Click(Start);
        for(int i=0;i<60;i++){if(i==30){Entry.Text=(C.Limit*.8).ToString();Click(Apply);} Advance();}
        if(sim.Value<=0||Trend.Points.Count!=60||(!C.Pump&&C.Limit>=2&&sim.Products==0))throw new Exception("趋势或计数");
        UpdateLayout();
        var bounds=units.Concat(new[]{Mode,Start,Stop,Apply,Fault,Confirm}).Select(b=>{
            var p=b.TranslatePoint(new Point(0,0),this);
            return new Rect(p.X,p.Y,b.ActualWidth,b.ActualHeight);
        }).ToArray();
        File.WriteAllLines(path+".layout.txt",bounds.Select(r=>r.ToString()));
        for(int i=0;i<bounds.Length;i++){
            var r=bounds[i];
            if(r.Width<=0 || r.X<0 || r.Y<0 || r.Right>ActualWidth || r.Bottom>ActualHeight ||
               bounds.Take(i).Any(a=>Rect.Intersect(a,r).Width>0 && Rect.Intersect(a,r).Height>0))
                throw new Exception("按钮越界或重叠");
        }
        var pic=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
        pic.Render(this);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(pic));
        using var file=File.Create(path);encoder.Save(file);
    }
    [STAThread] public static int Main(string[] args)
    {
        bool audit=args.Length==2 && args[0]=="--audit";
        string folder=audit?Path.GetFullPath(args[1]):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PlantApp");
        try{
            if(args.FirstOrDefault()=="--read-only"){
                using var feed=new StationMonitor(args);
                var screen=new TextBox{IsReadOnly=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    Padding=new Thickness(24),FontSize=17,Background=Brushes.MidnightBlue,Foreground=Brushes.White};
                var panel=new Window{Title="Modbus TCP · 现场只读监视",Width=800,Height=600,Content=screen};
                var refresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
                refresh.Tick+=(_,_)=>{var text=feed.Text;if(text!=screen.Text)screen.Text=text;};
                refresh.Start();
                return new Application().Run(panel);
            }
            Directory.CreateDirectory(folder);
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
            var cfg=JsonSerializer.Deserialize<Config>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"station.json")))!;
            cfg.Validate();
            string file=Path.Combine(folder,"simulation.db");
            if(audit && File.Exists(file))throw new IOException("测试目录已使用");
            var app=new Application();
            using(var db=new Journal(file)){
                using var session=new Session(cfg,db);
                session.Enable(args);
                var w=new MainWindow(cfg,db,session);
                if(session.Link!=null){
                    var qr=new BitmapImage();
                    qr.BeginInit();qr.CacheOption=BitmapCacheOption.OnLoad;
                    qr.StreamSource=new MemoryStream(session.Qr());qr.EndInit();
                    w.Share.Visibility=Visibility.Visible;
                    w.Share.Click+=(_,_)=>{
                        var popup=new Window{Title="扫码只读仿真 · 请勿转发",Owner=w,Width=390,Height=460,WindowStartupLocation=WindowStartupLocation.CenterOwner};
                        var panel=new StackPanel();
                        panel.Children.Add(new Image{Source=qr,Height=330});
                        panel.Children.Add(new TextBox{Text=session.Link,IsReadOnly=true,TextWrapping=TextWrapping.Wrap});
                        popup.Content=panel;popup.ShowDialog();
                    };
                }
                if(!audit){w.timer.Start();return app.Run(w);}
                w.Show();w.UpdateLayout();w.Audit(Path.Combine(folder,"preview.png"));w.Close();
            }
            using var check=new Journal(file);
            if(check.Last()!=cfg.Limit*.8 || check.Recent().Length<8 || check.Completed()!=1)throw new Exception("持久化");
            File.WriteAllText(Path.Combine(folder,"passed.txt"),"UI + SQLite PASS");
            return 0;
        } catch(Exception e){
            if(audit)Console.Error.WriteLine(e);else MessageBox.Show(e.Message,"启动失败");
            return 1;
        }
    }
}

