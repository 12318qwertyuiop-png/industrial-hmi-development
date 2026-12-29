using System.Text.Json;
namespace PlantApp;

sealed class Dashboard : Form
{
    readonly Session session;
    Simulator Sim=>session.Sim;
    readonly Label state=new(),metric=new(),note=new();
    readonly TextBox entry=new(){Width=90};
    readonly ListBox events=new();
    readonly Panel chart=new();
    readonly List<double> values=[];
    readonly System.Windows.Forms.Timer timer=new(){Interval=1000};
    readonly List<Button> units=[];
    readonly Button mode,start,stop,alarm,ack,apply;
    readonly Color accent=Color.FromArgb(86,223,195);
    static FlowLayoutPanel Row()=>new(){Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true};
    static Label Caption(string text,int size=11)=>new(){Text=text,AutoSize=true,Font=new Font("Microsoft YaHei UI",size),Margin=new Padding(4,7,12,4)};
    static Button Add(FlowLayoutPanel row,string label,Action run){
        var b=new Button{Text=label,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlatStyle=FlatStyle.Flat,
            BackColor=Color.LightSteelBlue,ForeColor=Color.FromArgb(12,30,51),Padding=new Padding(8,5,8,5),Margin=new Padding(4)};
        b.FlatAppearance.BorderSize=0;
        b.Click+=(_,_)=>run();
        row.Controls.Add(b);
        return b;
    }
    public Dashboard(Session context)
    {
        session=context;
        var cfg=Sim.C;
        AutoScaleMode=AutoScaleMode.Dpi;
        Text=cfg.Title;
        BackColor=Color.FromArgb(11,23,40);ForeColor=Color.WhiteSmoke;
        Font=new Font("Microsoft YaHei UI",11);
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(1080,710);MinimumSize=new Size(970,700);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(22),ColumnCount=2,RowCount=7};
        layout.ColumnStyles.Add(new(SizeType.Percent,55));layout.ColumnStyles.Add(new(SizeType.Percent,45));
        foreach(int h in new[]{68,46,104,0,48,62,62})
            layout.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
        Controls.Add(layout);
        void Wide(Control control,int index){
            layout.Controls.Add(control,0,index);layout.SetColumnSpan(control,2);
        }
        var top=Row();Wide(top,0);
        top.Controls.Add(Caption(cfg.Title,19));
        top.Controls.Add(Caption("离线仿真  /  未连接 PLC"));
        if(session.Link!=null)Add(top,"只读二维码",ShowQr);
        state.Dock=DockStyle.Fill;state.Font=new Font(Font.FontFamily,14);Wide(state,1);
        var row=Row();Wide(row,2);
        for(int i=0;i<cfg.Units.Length;i++){
            int j=i;
            units.Add(Add(row,cfg.Units[i],()=>{
                if(Sim.Auto||Sim.Alarm)return;
                Sim.Toggle(j);Log(cfg.Units[j]+(Sim.Running[j]?" 启动":" 停止"));
            }));
        }
        var navy=Color.FromArgb(20,38,61);
        chart.BackColor=events.BackColor=navy;events.ForeColor=ForeColor;
        chart.Dock=events.Dock=DockStyle.Fill;events.IntegralHeight=false;
        events.BorderStyle=BorderStyle.None;events.HorizontalScrollbar=true;
        events.Font=new Font(Font.FontFamily,10);
        chart.Paint+=PaintCurve;chart.Resize+=(_,_)=>chart.Invalidate();
        layout.Controls.Add(chart,0,3);layout.Controls.Add(events,1,3);
        metric.Dock=DockStyle.Fill;metric.ForeColor=accent;Wide(metric,4);
        var settings=Row();Wide(settings,5);
        settings.Controls.Add(Caption($"目标 (0, {cfg.Limit}] {session.Unit}"));
        entry.Text=Sim.Target.ToString();entry.Margin=new Padding(6,10,6,0);settings.Controls.Add(entry);
        apply=Add(settings,"应用设定",()=>{
            if(!double.TryParse(entry.Text,out double v)||!(v>0&&v<=cfg.Limit)){note.Text="设定超出范围";return;}
            Sim.Set(v);Log($"设定 {v:G10} {session.Unit}");
        });
        note.AutoSize=true;note.Margin=new Padding(12);note.ForeColor=Color.Wheat;settings.Controls.Add(note);
        var controls=Row();Wide(controls,6);
        mode=Add(controls,"切换手动",()=>{Sim.Mode();Log("模式切换，已停机");});
        start=Add(controls,"全部启动",()=>{Sim.All(true);Log("全部启动");});start.BackColor=accent;
        stop=Add(controls,"全部停止",()=>{Sim.All(false);Log("全部停止");});stop.BackColor=Color.LightSalmon;
        alarm=Add(controls,"模拟故障",()=>{Sim.Fault();Log(session.FaultName+(Sim.Alarm?"触发，已停机":"恢复，等待启动"));});
        ack=Add(controls,"确认报警",()=>{Sim.Confirm();Log("已确认 "+session.FaultName);});
        timer.Tick+=(_,_)=>Advance();
        FormClosed+=(_,_)=>timer.Dispose();
        Log("新仿真会话，初始停机");
    }
    void ShowQr(){
        using var stream=new MemoryStream(session.Qr());
        using var image=Image.FromStream(stream);
        using var dialog=new Form{Text="扫码只读仿真 · 请勿转发",ClientSize=new Size(380,440),StartPosition=FormStartPosition.CenterParent};
        dialog.Controls.Add(new PictureBox{Image=image,Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom});
        dialog.Controls.Add(new TextBox{Text=session.Link,Multiline=true,ReadOnly=true,Dock=DockStyle.Bottom,Height=68});
        dialog.ShowDialog(this);
    }
    void Log(string text){
        session.Record(text);note.Text=text;
        events.DataSource=session.Db.Recent();
        UpdatePanel();
    }
    void Advance(){
        session.Advance();values.Add(Sim.Value);
        if(values.Count>60)values.RemoveAt(0);
        UpdatePanel();
    }
    void UpdatePanel(){
        var s=Sim.Read();
        state.Text=(Sim.Auto?"自动":"手动")+"   /   "+s.Stage+(Sim.C.Pump?"":$"   ·   完成 {s.Products} 瓶")+
            (Sim.Alarm?"    "+session.FaultName+(Sim.Ack?" · 已确认，仍联锁":" · 未确认"):"    无活动报警");
        state.ForeColor=Sim.Alarm?Color.LightSalmon:ForeColor;
        mode.Text=Sim.Auto?"切换手动":"切换自动";
        alarm.Text=Sim.Alarm?"恢复条件":"模拟"+session.FaultName;
        ack.Enabled=Sim.Alarm&&!Sim.Ack;start.Enabled=!Sim.Alarm;
        for(int i=0;i<units.Count;i++){
            units[i].Text=Sim.C.Units[i]+" · "+s.States[i];
            units[i].BackColor=s.States[i]=="运行"?accent:Color.LightSteelBlue;
            units[i].TabStop=!Sim.Auto&&!Sim.Alarm;
        }
        metric.Text=$"当前 {s.Value:0.###} {session.Unit}    /    目标 {Sim.Target:G10}     ·     最近 60 秒";
        chart.Invalidate();
    }
    void PaintCurve(object? sender,PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var line=new Pen(accent,3);
        using var grid=new Pen(Color.FromArgb(49,76,100));
        for(int y=1;y<4;y++)g.DrawLine(grid,0,chart.Height*y/4,chart.Width,chart.Height*y/4);
        if(values.Count>1)g.DrawLines(line,values.Select((v,i)=>new PointF(i*(chart.Width-1)/59f,
            (float)(3+(chart.Height-6)*(1-v/Sim.C.Limit)))).ToArray());
    }
    void Audit(string dir){
        mode.PerformClick();units[0].PerformClick();
        if(!Sim.Running[0])throw new Exception("手动失败");
        mode.PerformClick();start.PerformClick();alarm.PerformClick();ack.PerformClick();
        if(start.Enabled||!Sim.Ack||Sim.Running.Any(x=>x))throw new Exception("联锁失败");
        alarm.PerformClick();
        if(Sim.Running.Any(x=>x))throw new Exception("意外重启");
        entry.Text="0";apply.PerformClick();if(note.Text!="设定超出范围")throw new Exception("越界");
        start.PerformClick();
        for(int i=0;i<60;i++){
            if(i==0||i==30){entry.Text=(Sim.C.Limit*(i==0?.6:.8)).ToString();apply.PerformClick();}
            Advance();
        }
        if(values.Count!=60||Sim.Value<=0||(!Sim.C.Pump&&Sim.C.Limit>=2&&Sim.Products==0))throw new Exception("趋势或产量");
        PerformLayout();Refresh();
        var buttons=units.Concat(new[]{mode,start,stop,alarm,ack,apply}).ToArray();
        var bounds=buttons.Select(b=>RectangleToClient(b.RectangleToScreen(b.ClientRectangle))).ToArray();
        File.WriteAllLines(Path.Combine(dir,"preview.png.layout.txt"),bounds.Select(r=>r.ToString()));
        for(int i=0;i<bounds.Length;i++){
            var r=bounds[i];
            if(r.Width<=0||!ClientRectangle.Contains(r)||bounds.Take(i).Any(a=>a.IntersectsWith(r)))
                throw new Exception("按钮越界或重叠");
        }
        using var bitmap=new Bitmap(Width,Height);
        DrawToBitmap(bitmap,new Rectangle(Point.Empty,Size));
        bitmap.Save(Path.Combine(dir,"preview.png"));
    }
    [STAThread] static int Main(string[] args){
        ApplicationConfiguration.Initialize();
        bool audit=args.Length==2&&args[0]=="--audit";
        try{
            if(args.FirstOrDefault()=="--read-only"){
                using var feed=new StationMonitor(args);
                using var window=new Form{Text="Modbus TCP · 现场只读监视",Width=800,Height=600};
                var screen=new RichTextBox{Dock=DockStyle.Fill,ReadOnly=true,BackColor=Color.MidnightBlue,
                    ForeColor=Color.White,Font=new Font("Microsoft YaHei UI",13)};
                window.Controls.Add(screen);
                using var refresh=new System.Windows.Forms.Timer{Interval=300};
                refresh.Tick+=(_,_)=>{var text=feed.Text;if(screen.Text!=text)screen.Text=text;};
                refresh.Start();Application.Run(window);
                return 0;
            }
            var dir=audit?args[1]:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PlantApp");
            Directory.CreateDirectory(dir);
            var file=Path.Combine(dir,"simulation.db");
            if(audit&&File.Exists(file))throw new IOException("测试目录已使用");
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
            var cfg=JsonSerializer.Deserialize<Config>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"station.json")))!;
            using(var db=new Journal(file)){
                using var session=new Session(cfg,db);
                session.Enable(args);
                using var w=new Dashboard(session);
                if(!audit){w.timer.Start();Application.Run(w);return 0;}
                w.Show();w.Audit(dir);w.Close();
            }
            using var check=new Journal(file);
            if(check.Completed()!=1||check.Last()!=cfg.Limit*.8||check.Recent().Length<8)throw new Exception("持久化");
            File.WriteAllText(Path.Combine(dir,"passed.txt"),"WinForms UI + SQLite PASS");
            return 0;
        }catch(Exception e){if(audit)Console.Error.WriteLine(e);else MessageBox.Show(e.Message);return 1;}
    }
}