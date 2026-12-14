using Button=System.Windows.Controls.Button;
using TextBlock=System.Windows.Controls.TextBlock;
using DispatcherTimer=System.Windows.Threading.DispatcherTimer;
using Vis=System.Windows.Visibility;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Threading;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Diagnostics;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Globalization;


partial class Practice {
    static IEnumerable<OcrWord> Read(Bitmap image, int scale) {
        using (var b = new Bitmap(image.Width*scale, image.Height*scale, PixelFormat.Format32bppArgb)) {
            using (var g = Graphics.FromImage(b)) {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(image, 0, 0, b.Width,b.Height);
            }
            var data = b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,b.PixelFormat);
            var pixels = new byte[data.Stride*b.Height];
            try { Marshal.Copy(data.Scan0,pixels,0,pixels.Length); }
            finally { b.UnlockBits(data); }
            var engine = OcrEngine.TryCreateFromLanguage(new Language("ru"));
            if (engine == null) throw new Exception("Нет русского распознавания текста Windows");
            var writer = new Windows.Storage.Streams.DataWriter();
            writer.WriteBytes(pixels);
            using (var frame = SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(), BitmapPixelFormat.Bgra8,b.Width,b.Height,BitmapAlphaMode.Ignore)) {
                var job = engine.RecognizeAsync(frame);
                for(int i=0;i<500 && job.Status==Windows.Foundation.AsyncStatus.Started;i++) Thread.Sleep(10);
                var result = new List<OcrWord>();
                foreach(var line in job.GetResults().Lines) foreach(var word in line.Words) result.Add(word);
                return result;
            }
        }
    }

    const string Answer="Приступил";
    const string Topic="Приступил к практике ";
    static readonly TimeZoneInfo Moscow=TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time");
    static DateTime Now { get {return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,Moscow);} }
    static string Clean(string s) { return Regex.Replace(s??"", @"[\p{Cf}]", "").Trim(); }
    static string DateLabel(DateTime day) {return day.ToString("dd.MM",CultureInfo.InvariantCulture);}
    static bool IsChat(string title) {
        return Regex.IsMatch(Clean(title),@"^"+Regex.Escape(Chat)+@"(?:\s+[–—-]\s+(?:Telegram\s*)?(?:\([\d\s]+\))?)?$");
    }
    delegate bool Callback(IntPtr window,IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback f,IntPtr p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    static string Title(IntPtr h) { var b=new StringBuilder(512); GetWindowText(h,b,b.Capacity);return b.ToString(); }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int n);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr h,int index);
    static bool IsMainCandidate(string windowClass,int style) {
        const int ToolWindow=0x80,NoActivate=0x08000000;
        return (style & (ToolWindow|NoActivate))==0 &&
            !windowClass.Contains("QWindowTool") && !windowClass.Contains("QWindowPopup");
    }
    // Уведомления и окна звонков не должны мешать поиску в списке чатов.
    // Если совпадений несколько, не выбираем аккаунт наугад.
    static IntPtr SelectWindow(IEnumerable<IntPtr> windows,Func<IntPtr,bool> selected,Func<IntPtr,bool> listed) {
        var matches=windows.Where(selected).ToList();
        if(matches.Count==0)matches=windows.Where(listed).ToList();
        if(matches.Count>1)throw new Exception("Группа найдена в нескольких окнах Telegram. Оставьте одно нужное окно.");
        return matches.SingleOrDefault();
    }
    static IntPtr LocateWindow() {
        var wins=ChatWindows();
        return SelectWindow(wins,h=>IsChat(Title(h)),h=>{
            try {return Group(h)!=null;}
            catch(ElementNotAvailableException){return false;}
            catch(COMException){return false;}
        });
    }
    class Poll {
        public string Question,Sender,Options,Status;
        public Rectangle Box;
        public bool Voted {get {return Options.Contains("✓") || Options.Contains("✔");}}
        public bool Matches(DateTime day) {return Sender==Author && Question==Topic+DateLabel(day);}
        public bool Ready(DateTime day) {
            return Matches(day) && !Voted && Regex.IsMatch(Options,@"^Приступил(?:\s*\(\d+%,\s*[\d\s]+\))?$")
                && Regex.IsMatch(Status,@"\bопрос\b",RegexOptions.IgnoreCase) && !Regex.IsMatch(Status,@"закры|заверш|несколько|множеств|викторин",RegexOptions.IgnoreCase);
        }
    }
    static List<Poll> Polls(IntPtr h) {
        var win=AutomationElement.FromHandle(h);
        var list=win.FindFirst(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.List),
            new PropertyCondition(AutomationElement.NameProperty,"Сообщения")));
        if(list==null) throw new Exception("Не найден список сообщений. Проверьте язык и окно Telegram.");
        var result=new List<Poll>();
        var rows=list.FindAll(TreeScope.Children,Condition.TrueCondition);
        foreach(AutomationElement row in rows) {
            var name=Clean(row.Current.Name);
            if(!name.Contains(Topic)) continue;
            var fields=new Dictionary<string,string>();
            foreach(AutomationElement field in row.FindAll(TreeScope.Children,Condition.TrueCondition)){
                string key=Clean(field.Current.Name);
                fields[key]=Clean(field.GetCurrentPropertyValue(ValuePattern.ValueProperty) as string);
            }
            if(!new[]{"Вопрос","Варианты ответа","Статус опроса","Отправитель"}.All(fields.ContainsKey)) continue;
            var r=row.Current.BoundingRectangle;
            result.Add(new Poll{Sender=fields["Отправитель"],Question=fields["Вопрос"],Options=fields["Варианты ответа"],
                Status=fields["Статус опроса"],Box=r.IsEmpty? Rectangle.Empty:new Rectangle((int)r.X,(int)r.Y,(int)r.Width,(int)r.Height)});
        }
        if(!IsChat(Title(h))) throw new Exception("Выбран другой чат.");
        return result;
    }
    static string Check() {
        if(Chat=="")return "Сначала укажите группу и автора в настройках.";
        var h=LocateWindow();
        if(h==IntPtr.Zero)return "Группа не найдена. Откройте папку Telegram, где она есть в списке чатов.";
        if(!IsChat(Title(h)))
            return "Группа найдена в списке чатов. Чтобы проверить опрос, откройте её и повторите проверку.";
        var polls=Polls(h);
        var p=polls.LastOrDefault(x=>x.Sender==Author && x.Question.StartsWith(Topic));
        if(p==null) return "Окно найдено. В загруженной истории нет подходящих опросов.";
        return "Чат найден. Опросов в истории: "+polls.Count+". Последний: "+p.Question+
             "\r\n"+p.Status+" | "+p.Options+"\r\n"+(IsIconic(h)?"Окно свёрнуто.":"");
    }

    static AutomationElement Group(IntPtr h) {
        var list=AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.List),
            new PropertyCondition(AutomationElement.NameProperty,"Чаты")));
        if(list==null) return null;
        var matches=new List<AutomationElement>();
        foreach(AutomationElement item in list.FindAll(TreeScope.Children,Condition.TrueCondition)){
            if(!Clean(item.Current.Name).Contains(Chat)) continue;
            bool group=false,exact=false;
            foreach(AutomationElement cell in item.FindAll(TreeScope.Children,Condition.TrueCondition)) {
                string key=Clean(cell.Current.Name),value=Clean(cell.GetCurrentPropertyValue(ValuePattern.ValueProperty) as string);
                if(key=="Тип" && value=="Группа") group=true;
                if(key=="Название" && value==Chat) exact=true;
            }
            if(group && exact) matches.Add(item);
        }
        return matches.Count==1 ? matches[0] : null;
    }
    static List<IntPtr> ChatWindows() {
        var found=new List<IntPtr>();
        int[] pids=Process.GetProcessesByName("Telegram").Select(p=>p.Id).ToArray();
        EnumWindows(delegate(IntPtr h,IntPtr unused) {
            int pid; GetWindowThreadProcessId(h,out pid);
            if(pids.Contains(pid) && (IsWindowVisible(h)||IsIconic(h)) && Title(h).Length!=0) {
                var name=new StringBuilder(160);
                GetClassName(h,name,name.Capacity);
                if(IsMainCandidate(name.ToString(),GetWindowLong(h,-20)))found.Add(h);
            }
            return true;
        },IntPtr.Zero);
        return found;
    }

    static Point? Locate(Bitmap img,string date) {
        // Ищем два разных слова в пределах одной карточки, включая дату в первой строке.
        foreach(int k in new[]{2,3,1}) {
            if(img.Width*k>OcrEngine.MaxImageDimension || img.Height*k>OcrEngine.MaxImageDimension) continue;
            var words=Read(img,k).ToArray();
            var labels=words.Where(w=>string.Equals(w.Text,Answer,StringComparison.OrdinalIgnoreCase)).OrderBy(w=>w.BoundingRect.Top).ToArray();
            if(labels.Length!=2) continue;
            var q=labels[0].BoundingRect; var a=labels[1].BoundingRect;
            if(q.Height<=0 || a.Top-q.Top<2*q.Height || a.Top-q.Top>10*q.Height || 
               a.Left<q.Left || a.Left-q.Left>9*q.Height) continue;
            if(!words.Any(w=>w.Text==date && Math.Abs(w.BoundingRect.Top-q.Top)<q.Height && w.BoundingRect.Left>q.Right)) continue;
            return new Point((int)((a.Left+a.Width/2)/k),(int)((a.Top+a.Height/2)/k));
        }
        return null;
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint type);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point pos);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [StructLayout(LayoutKind.Sequential)] struct MouseData {
        public int x,y;
        public uint data,flags,time;
        public IntPtr extra;
    }
    // INPUT contains an aligned union. On Windows x64 the mouse payload starts
    // at byte 8 and occupies 32 bytes. Keep it nested so the runtime pads it.
    [StructLayout(LayoutKind.Sequential)] struct MouseInput {
        public uint type;
        public MouseData mouse;
    }
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,MouseInput[] events,int size);
    static MouseInput[] ClickPair(){
        return new[]{
            new MouseInput{mouse=new MouseData{flags=2}},
            new MouseInput{mouse=new MouseData{flags=4}}
        };
    }
    static bool Over(IntPtr h,Point pt) {
        return GetForegroundWindow()==h && GetAncestor(WindowFromPoint(pt),2)==h && IsChat(Title(h));
    }
    static DateTime lastRaise=DateTime.MinValue;
    // Если Windows не даёт вывести свёрнутое окно, попросить уже запущенный Telegram показать его.
    static void RaiseExisting() {
        if(Now-lastRaise<TimeSpan.FromMinutes(2)) return;
        var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Telegram Desktop","Telegram.exe");
        var running=Process.GetProcessesByName("Telegram");
        if(running.Length!=1 || !string.Equals(running[0].MainModule.FileName,path,StringComparison.OrdinalIgnoreCase)) return;
        lastRaise=Now;
        using(var launcher=Process.Start(new ProcessStartInfo(path){UseShellExecute=false})) Thread.Sleep(1800);
    }
    static DateTime lastPrompt=DateTime.MinValue;
    class FocusNotice:System.Windows.Forms.Form {
        protected override bool ShowWithoutActivation {get{return true;}}
    }
    // Give the user a normal activation button when Windows keeps another app in front.
    // The notice cannot cast a vote. The caller must re-read and validate the poll.
    static void RequestFocus(IntPtr h,DateTime until) {
        if(Now>=until || Now-lastPrompt<TimeSpan.FromSeconds(60))return;
        lastPrompt=Now;
        Log("Ожидание окна Telegram на переднем плане. Откройте его до "+until.ToString("HH:mm:ss")+" МСК.");
        using(var form=new FocusNotice())
        using(var timer=new System.Windows.Forms.Timer()) {
            form.Text="Практика";
            form.TopMost=true;
            form.ShowInTaskbar=false;
            form.FormBorderStyle=System.Windows.Forms.FormBorderStyle.FixedToolWindow;
            form.StartPosition=System.Windows.Forms.FormStartPosition.Manual;
            form.ClientSize=new Size(398,142);
            form.BackColor=Color.White;
            var area=System.Windows.Forms.Screen.FromHandle(h).WorkingArea;
            form.Location=new Point(area.Right-form.Width-20,area.Bottom-form.Height-20);
            var label=new System.Windows.Forms.Label{Left=16,Top=12,Width=368,Height=68,
                Font=new Font("Segoe UI",10),Text="Windows не переключила окно. Откройте Telegram до "+
                until.ToString("HH:mm:ss")+" МСК для автоответа «Приступил»."};
            var button=new System.Windows.Forms.Button{Left=16,Top=86,Width=364,Height=40,
                Font=new Font("Segoe UI",10),Text="Открыть Telegram",BackColor=Color.FromArgb(22,109,229),
                ForeColor=Color.White,FlatStyle=System.Windows.Forms.FlatStyle.Flat};
            form.Controls.Add(label);form.Controls.Add(button);
            button.Click+=delegate {if(Now<until && IsChat(Title(h)))SetForegroundWindow(h);form.Close();};
            timer.Interval=250;
            timer.Tick+=delegate {if(GetForegroundWindow()==h || Now>=until ||
                !IsChat(Title(h)) || Now-lastPrompt>=TimeSpan.FromSeconds(30))form.Close();};
            timer.Start();
            System.Windows.Forms.Application.Run(form);
        }
    }
    static void Activate(IntPtr h,DateTime until) {
        if(IsIconic(h)) {ShowWindowAsync(h,9); Thread.Sleep(700);}
        if(GetForegroundWindow()!=h) {SetForegroundWindow(h); Thread.Sleep(600);}
        if(GetForegroundWindow()!=h) {
            try {AutomationElement.FromHandle(h).SetFocus();Thread.Sleep(400);}
            catch(InvalidOperationException) {}
            catch(System.Windows.Automation.ElementNotAvailableException) {}
            catch(COMException) {}
        }
        if(GetForegroundWindow()!=h) RaiseExisting();
        if(GetForegroundWindow()!=h && IsChat(Title(h)))RequestFocus(h,until);
        if(GetForegroundWindow()!=h) throw new Exception("Ожидание окна Telegram на переднем плане.");
    }
    static IntPtr OpenGroup() {
        var h=LocateWindow();
        if(h==IntPtr.Zero) {
            RaiseExisting();
            h=LocateWindow();
        }
        if(h==IntPtr.Zero)throw new Exception("Группа «"+Chat+"» не найдена. Проверьте список чатов и активный аккаунт.");
        if(IsIconic(h)) {ShowWindowAsync(h,9);Thread.Sleep(700);}
        if(!IsChat(Title(h))) {
            var group=Group(h);
            if(group==null) throw new Exception("Список чатов изменился.");
            ((InvokePattern)group.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            for(int i=0;i<30 && !IsChat(Title(h));i++)Thread.Sleep(100);
            Thread.Sleep(500);
            if(!IsChat(Title(h))) throw new Exception("Ожидание открытия нужной группы.");
        }
        return h;
    }
    static Point Target(IntPtr h,Poll poll,DateTime day) {
        Rectangle r=poll.Box;
        if(r.Height<70 || r.Width<150 || r.Height>800 || !System.Windows.Forms.SystemInformation.VirtualScreen.Contains(r))
            throw new Exception("Опрос за пределами экрана. Откройте последние сообщения группы.");
        if(!Over(h,new Point(r.Left+r.Width/2,r.Top+r.Height/2))) throw new Exception("Карточка опроса перекрыта.");
        using(var b=new Bitmap(r.Width,r.Height)) {
            using(var g=Graphics.FromImage(b)) g.CopyFromScreen(r.Location,Point.Empty,r.Size);
            var p=Locate(b,DateLabel(day));
            if(!p.HasValue) throw new Exception("Не удалось точно определить положение ответа.");
            var pt=p.Value; pt.Offset(r.Location);
            if(!Over(h,pt)) throw new Exception("Ответ перекрыт другим окном.");
            return pt;
        }
    }
    static Poll Current(IntPtr h,DateTime day) {
        var polls=Polls(h).Where(p=>p.Matches(day)).ToArray();
        if(polls.Length>1) throw new Exception("Найдено несколько опросов за сегодня. Автоматический выбор отменён.");
        return polls.SingleOrDefault();
    }
    static string Chat="",Author="";
    static int From=540,To=600,Step=10,Low=0,High=10;
    static string TaskName="AvtoOpross-Practice";
    static string Config {get{return Path.Combine(Folder,"settings.ini");}}
    static string Display(int m){return (m/60).ToString("00")+":"+(m%60).ToString("00");}
    static int Minutes(string s){
        if(!Regex.IsMatch(s,@"^([01]\d|2[0-3]):[0-5]\d$"))throw new FormatException("Введите время в формате ЧЧ:ММ.");
        return int.Parse(s.Substring(0,2))*60+int.Parse(s.Substring(3));
    }
    static void ParseSettings(string[] a){
        if(a.Length<7 || a[0].Trim()=="" || a[1].Trim()=="") throw new FormatException("Укажите группу и полное имя автора.");
        int f=Minutes(a[2]),t=Minutes(a[3]),step=int.Parse(a[4]),lo=int.Parse(a[5]),hi=int.Parse(a[6]);
        if(f>=t || step<1 || step>120 || lo<0 || hi<lo || hi>60 || t+hi>=1440)
            throw new FormatException("Укажите интервал 1–120 мин, задержку 0–60 мин и время в пределах одного дня.");
        Chat=a[0].Trim();Author=a[1].Trim();From=f;To=t;Step=step;Low=lo;High=hi;
        if(a.Length==8 && Regex.IsMatch(a[7],@"^TelegramPractice-[A-Za-z0-9]+$")) TaskName=a[7];
    }
    static string[] Values(){
        return new[]{Chat,Author,Display(From),Display(To),Step.ToString(),Low.ToString(),High.ToString(),TaskName};
    }
    static bool SearchTime(DateTime t) {
        int minute=t.Hour*60+t.Minute;
        return t.DayOfWeek!=System.DayOfWeek.Saturday && t.DayOfWeek!=System.DayOfWeek.Sunday && minute>=From && minute<=To;
    }
    static DateTime NextCheck(DateTime t) {
        int now=t.Hour*60+t.Minute;
        if(now>=To)return t.Date.AddDays(1);
        return t.Date.AddMinutes(Math.Min(To,From+((now-From)/Step+1)*Step));
    }
    static DateTime Deadline(DateTime detected) {
        var end=detected.AddMinutes(High).AddSeconds(Low==High?30:0);
        var limit=detected.Date.AddMinutes(To+High+1);
        return end<limit ? end : limit;
    }
    static DateTime ChooseTime(DateTime detected,Random random) {
        return detected.AddSeconds(random.Next(Low*60,Math.Max(Low*60+1,High*60-5)));
    }
    static bool Allowed(DateTime t,DateTime start,DateTime end) {
        return t>=start && t<end && t.Date==start.Date &&
            t.DayOfWeek!=System.DayOfWeek.Saturday && t.DayOfWeek!=System.DayOfWeek.Sunday;
    }
    static void WaitUntil(DateTime target) {
        while(true) {
            double ms=(target-Now).TotalMilliseconds;
            if(ms<=0 || ms>TimeSpan.FromHours(25).TotalMilliseconds) return;
            Thread.Sleep((int)Math.Min(5000,Math.Ceiling(ms)));
        }
    }
    static string Folder=AppDomain.CurrentDomain.BaseDirectory;
    static string Flag(DateTime d) {return Path.Combine(Folder,"attempt-"+d.ToString("yyyy-MM-dd")+".txt");}
    static void Log(string message) {
        File.AppendAllText(Path.Combine(Folder,"practice.log"),Now.ToString("yyyy-MM-dd HH:mm:ss")+" МСК  "+message+Environment.NewLine,Encoding.UTF8);
    }
    static bool TryVote(DateTime start,DateTime end) {
        var h=OpenGroup();
        var p=Current(h,start);
        if(p==null) throw new Exception("Жду опрос за "+DateLabel(start)+".");
        if(p.Voted) {Log("Уже есть отметка. Повторного нажатия не будет.");return true;}
        if(!p.Ready(start)) {Log("Опрос закрыт или формат ответа изменился. Пропуск.");return true;}
        Activate(h,end);
        if(!Allowed(Now,start,end) || !IsChat(Title(h)))return false;
        p=Current(h,start);
        if(p==null || !p.Ready(start)) return false;
        var pt=Target(h,p,start);
        var again=Current(h,start);
        if(again==null || !again.Ready(start) || again.Box!=p.Box || Target(h,again,start)!=pt) return false;
        if(!Allowed(Now,start,end) || !Over(h,pt) || File.Exists(Flag(start))) return false;
        if(new[]{1,2,4,16,17,18}.Any(key=>GetAsyncKeyState(key)<0)) return false;
        Point old,here;
        if(!GetCursorPos(out old) || !SetCursorPos(pt.X,pt.Y)) return false;
        try {
            Thread.Sleep(90);
            if(!GetCursorPos(out here) || here!=pt || !Over(h,pt) || !Allowed(Now,start,end)) return false;
            using(var marker=new FileStream(Flag(start),FileMode.CreateNew,FileAccess.Write))
            using(var w=new StreamWriter(marker)) w.WriteLine("Зарезервирована одна попытка. Итог см. в practice.log");
            if(!GetCursorPos(out here) || here!=pt || !Over(h,pt) || !Allowed(Now,start,end)) {
                Log("Условия изменились перед нажатием. Проверьте опрос вручную.");return true;
            }
            var clicks=ClickPair();
            uint sent=SendInput(2,clicks,Marshal.SizeOf(typeof(MouseInput)));
            if(sent!=2) {
                int code=Marshal.GetLastWin32Error();
                if(sent==1)SendInput(1,new[]{clicks[1]},Marshal.SizeOf(typeof(MouseInput)));
                Log("Windows приняла "+sent+" из 2 событий мыши (код "+code+"). Проверьте ответ вручную.");return true;
            }
        } finally {
            Thread.Sleep(120);
            if(GetCursorPos(out here) && here==pt) SetCursorPos(old.X,old.Y);
        }
        for(int i=0;i<5;i++) {
            Thread.Sleep(1300);
            if(!IsChat(Title(h))) break;
            var after=Current(h,start);
            if(after!=null && after.Voted) {Log("Telegram показал галочку у ответа «Приступил».");return true;}
        }
        Log("Нажатие выполнено, галочка не подтверждена. Проверьте вручную. Повтора не будет.");
        return true;
    }
    static readonly Random DelayRandom=new Random();
    static void Respond(DateTime detected) {
        var start=ChooseTime(detected,DelayRandom);
        var end=Deadline(detected);
        Log("Опрос найден. Ответ запланирован на "+start.ToString("HH:mm:ss")+" МСК.");
        WaitUntil(start);
        string previous="";
        while(Allowed(Now,start,end)) {
            try { if(TryVote(start,end)) return; }
            catch(Exception e) {
                if(File.Exists(Flag(start))) {Log("Попытка выполнена, результат не установлен. Проверьте вручную.");return;}
                if(previous!=e.Message) {previous=e.Message;Log(previous);}
            }
            var retry=Now.AddSeconds(3);
            WaitUntil(retry<end ? retry : end);
        }
        Log("Время ответа истекло. Голос не отправлен.");
    }
    static void Run() {
        if(Chat=="" || Author==""){Log("Настройте группу и автора.");return;}
        DateTime now=Now;
        if(!SearchTime(now)) {Log("Вне расписания. Пропуск.");return;}
        if(File.Exists(Flag(now))) {Log("Сегодня попытка уже была.");return;}
        var last=now.Date.AddMinutes(To);
        while(now.Date==last.Date && SearchTime(now)) {
            Poll poll=null;
            try {
                poll=Current(OpenGroup(),now);
                if(poll==null) Log("Проверка чата. Опрос за "+DateLabel(now)+" пока не найден.");
            } catch(Exception e) {Log("Не удалось проверить чат. "+e.Message);}
            if(poll!=null) {
                if(poll.Voted) {Log("Уже есть отметка. Повторного нажатия не будет.");return;}
                if(!poll.Ready(now)) {Log("Опрос закрыт или формат ответа изменился. Пропуск.");return;}
                var detected=Now;
                if(detected.Date==now.Date && SearchTime(detected)) Respond(detected);
                else Log("Время поиска истекло. Голос не отправлен.");
                return;
            }
            var next=NextCheck(now);
            if(next>last) break;
            WaitUntil(next);
            now=Now;
        }
        Log("Поиск завершён. Опрос не найден, голос не отправлен.");
    }

    const string Layout=@"<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" Title=""Практика"" Width=""504"" Height=""662"" WindowStartupLocation=""CenterScreen"" ResizeMode=""CanMinimize"" Background=""#F8FAFE"" Foreground=""#16243B"" FontSize=""14"" FontFamily=""Segoe UI"" UseLayoutRounding=""True"" TextOptions.TextFormattingMode=""Display"">
<Viewbox Stretch=""Uniform""><Grid Width=""488"" Height=""622"" TextElement.FontSize=""14"" TextElement.FontFamily=""Segoe UI"" TextElement.Foreground=""#16243B""><Grid.Resources>
 <Style TargetType=""Button"">
  <Setter Property=""Cursor"" Value=""Hand""/><Setter Property=""Foreground"" Value=""#2D537D""/>
  <Setter Property=""FontWeight"" Value=""SemiBold""/>
  <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""Button"">
    <Border x:Name=""bg"" Background=""Transparent"" CornerRadius=""9"" Padding=""12,9""><ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/></Border>
    <ControlTemplate.Triggers>
     <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""bg"" Property=""Background"" Value=""#E6EFFB""/></Trigger>
     <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""bg"" Property=""Background"" Value=""#D4E5FB""/></Trigger>
     <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""bg"" Property=""Opacity"" Value="".55""/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType=""Path""><Setter Property=""Stroke"" Value=""#547299""/><Setter Property=""StrokeThickness"" Value=""1.7""/><Setter Property=""StrokeLineJoin"" Value=""Round""/><Setter Property=""StrokeStartLineCap"" Value=""Round""/><Setter Property=""StrokeEndLineCap"" Value=""Round""/></Style>
</Grid.Resources>
 <Grid.RowDefinitions><RowDefinition Height=""84""/><RowDefinition Height=""322""/><RowDefinition Height=""140""/><RowDefinition Height=""76""/></Grid.RowDefinitions>
 <Grid Margin=""28,8,28,0"">
  <Grid Width=""42"" Height=""42"" HorizontalAlignment=""Left"">
   <Ellipse Fill=""#1879EE""/><Path Stroke=""White"" StrokeThickness=""3.5"" Data=""M11,21 L18,28 L31,14""/>
  </Grid>
  <StackPanel Margin=""55,0,0,0"" VerticalAlignment=""Center"" HorizontalAlignment=""Left"">
   <TextBlock Name=""GroupTitle"" Text=""Практика"" MaxWidth=""244"" TextTrimming=""CharacterEllipsis"" FontWeight=""SemiBold"" FontSize=""20""/>
   <TextBlock Text=""Telegram Desktop"" Foreground=""#60718C"" FontSize=""13"" Margin=""0,1,0,0""/>
  </StackPanel>
  <Border Name=""Badge"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Background=""#E9EEF6"" Padding=""12,6"" CornerRadius=""15"">
   <StackPanel Orientation=""Horizontal""><Ellipse Name=""Dot"" Width=""8"" Height=""8"" Fill=""#627A95"" Margin=""0,1,7,0""/><TextBlock Name=""Status"" Text=""Проверка"" FontWeight=""SemiBold"" FontSize=""13""/></StackPanel>
  </Border>
 </Grid>
 <StackPanel Grid.Row=""1"" VerticalAlignment=""Center"">
  <Button Name=""Switch"" HorizontalAlignment=""Center"" IsEnabled=""False"" Width=""338"" Height=""257"" Foreground=""#152741"">
   <Button.Template><ControlTemplate TargetType=""Button""><Border Background=""Transparent""><ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/></Border></ControlTemplate></Button.Template>
   <StackPanel>
    <Grid Width=""220"" Height=""220"" Name=""Dial"" RenderTransformOrigin="".5,.5""><Grid.RenderTransform><ScaleTransform/></Grid.RenderTransform>
     <Ellipse Margin=""4"" Stroke=""#DCE8F8"" StrokeThickness=""1"" Fill=""#F0F6FF""/>
     <Canvas Name=""Ticks"" Width=""220"" Height=""220""/>
     <Ellipse Margin=""24"" Stroke=""#CFE3FF"" StrokeThickness=""1.5"" Fill=""#E2EEFE""/>
     <Ellipse Margin=""33""><Ellipse.Fill><LinearGradientBrush StartPoint="".2,0"" EndPoint="".8,1""><GradientStop Color=""#349DFF"" Offset=""0""/><GradientStop Color=""#1463DB"" Offset=""1""/></LinearGradientBrush></Ellipse.Fill>
      <Ellipse.Effect><DropShadowEffect BlurRadius=""16"" ShadowDepth=""6"" Opacity="".24"" Color=""#155AF0""/></Ellipse.Effect>
     </Ellipse>
     <Rectangle Name=""StopShape"" Width=""46"" Height=""46"" RadiusX=""9"" RadiusY=""9"" Fill=""White"" Visibility=""Collapsed""/>
     <Path Name=""PlayShape"" Fill=""White"" StrokeThickness=""0"" Data=""M 94,84 Q 88,80 88,89 L 88,131 Q 88,140 96,135 L 133,114 Q 141,110 133,105 Z"" Visibility=""Collapsed""/>
     <TextBlock Name=""Busy"" Text=""•••"" FontWeight=""Bold"" FontSize=""24"" Foreground=""White"" HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
    </Grid>
    <TextBlock Name=""Caption"" Text=""Проверяю расписание"" FontSize=""25"" FontWeight=""SemiBold"" TextAlignment=""Center"" Margin=""0,1,0,0""/>
   </StackPanel>
  </Button>
  <TextBlock Name=""Next"" Foreground=""#526886"" FontSize=""14"" Margin=""16,6,16,0"" TextAlignment=""Center"" TextWrapping=""Wrap"" Text="" ""/>
 </StackPanel>
 <Border Grid.Row=""2"" Margin=""30,0"" Background=""White"" BorderThickness=""1"" BorderBrush=""#E0E7F1"" CornerRadius=""16"" Padding=""18,7"">
  <UniformGrid Rows=""3"">
   <Grid><Canvas Width=""22"" Height=""22"" HorizontalAlignment=""Left""><Path Data=""M 3,6 Q 3,4 5,4 H 17 Q 19,4 19,6 V 17 Q 19,19 17,19 H 5 Q 3,19 3,17 Z M3,9 H19 M7,2 V6 M15,2 V6""/></Canvas><TextBlock Margin=""34,0,0,0"" VerticalAlignment=""Center"" Foreground=""#526580"">По будням</TextBlock><TextBlock VerticalAlignment=""Center"" HorizontalAlignment=""Right"" FontWeight=""SemiBold"" Name=""Range""></TextBlock></Grid>
   <Grid><Canvas Width=""22"" Height=""22"" HorizontalAlignment=""Left""><Path Data=""M 11,2 A 9,9 0 1 1 10.99,2 Z M11,6 V11 L15,13""/></Canvas><TextBlock Margin=""34,0,0,0"" VerticalAlignment=""Center"" Foreground=""#526580"">Проверка чата</TextBlock><TextBlock VerticalAlignment=""Center"" HorizontalAlignment=""Right"" FontWeight=""SemiBold"" Name=""Interval""></TextBlock></Grid>
   <Grid><Canvas Width=""22"" Height=""22"" HorizontalAlignment=""Left""><Path Data=""M 3,11 L9,17 L19,5""/></Canvas><TextBlock Margin=""34,0,0,0"" VerticalAlignment=""Center"" Foreground=""#526580"">Автоответ</TextBlock><TextBlock VerticalAlignment=""Center"" HorizontalAlignment=""Right"" FontWeight=""SemiBold"" Name=""Delay""></TextBlock></Grid>
  </UniformGrid>
 </Border>
 <Grid Grid.Row=""3"" Margin=""28,0"">
  <Button Name=""Test"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"" ToolTip=""Проверить доступ к группе без голосования""><StackPanel Orientation=""Horizontal""><Canvas Width=""24"" Height=""20""><Path Data=""M 8,2 A 6.5,6.5 0 1 1 7.99,2 Z M13,13 L18,18""/></Canvas><TextBlock Name=""TestText"">Проверить чат</TextBlock></StackPanel></Button>
  <Button Name=""Options"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"">Настройки</Button>
  <Button Name=""History"" HorizontalAlignment=""Right"" VerticalAlignment=""Center""><StackPanel Orientation=""Horizontal""><Canvas Width=""24"" Height=""20""><Path Data=""M2,5 H16 M2,10 H16 M2,15 H12""/></Canvas><TextBlock>Журнал</TextBlock></StackPanel></Button>
 </Grid>
</Grid>
</Viewbox>
</Window>";


    static string LogPath {get {return Path.Combine(Folder,"practice.log");}}
    class State {
        public bool Enabled, Running;
        public DateTime Next;
    }
    static State Scheduler(bool? enable) {
        dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        service.Connect();
        dynamic root=service.GetFolder(@"\");
        dynamic job=null;
        try {job=root.GetTask(TaskName);}
        catch(COMException ex) {
            if(ex.ErrorCode!=unchecked((int)0x80070002) && ex.ErrorCode!=unchecked((int)0x80070003))throw;
        }
        if(job==null && enable!=true)return new State();
        string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
        if(job!=null) {
            dynamic a=job.Definition.Actions.Item(1);
            if(!string.Equals((string)a.Path,exe,StringComparison.OrdinalIgnoreCase) || (string)a.Arguments!="--run")
                throw new Exception("Запустите приложение из исходной папки. В Планировщике уже есть задание для другой копии.");
        }
        if(enable==true) {
            if(Chat.Length==0 || Author.Length==0) throw new Exception("Сначала укажите группу и автора в настройках.");
            dynamic def=service.NewTask(0);
            string user=System.Security.Principal.WindowsIdentity.GetCurrent().Name;
            def.Principal.UserId=user;def.Principal.LogonType=3;def.Principal.RunLevel=0;
            def.RegistrationInfo.Description="Практика · "+Display(From)+" – "+Display(To)+" МСК";
            def.Settings.StartWhenAvailable=true;
            def.Settings.StopIfGoingOnBatteries=false;def.Settings.DisallowStartIfOnBatteries=false;
            def.Settings.MultipleInstances=2;
            def.Settings.ExecutionTimeLimit="PT"+(To-From+High+5)+"M";
            dynamic trigger=def.Triggers.Create(3);
            trigger.DaysOfWeek=(short)62;trigger.WeeksInterval=(short)1;
            trigger.StartBoundary=Now.Date.AddMinutes(From).ToString("yyyy-MM-dd'T'HH:mm:ss",CultureInfo.InvariantCulture)+"+03:00";
            dynamic act=def.Actions.Create(0);
            act.Path=exe;act.Arguments="--run";act.WorkingDirectory=Folder;
            job=root.RegisterTaskDefinition(TaskName,def,job==null?2:4,user,null,3);
            if(SearchTime(Now) && !File.Exists(Flag(Now)) && (int)job.GetInstances(0).Count==0)job.Run(null);
        }
        if(enable==false){job.Enabled=false;job.Stop(0);}
        if(enable.HasValue) {
            job=root.GetTask(TaskName);
            if((bool)job.Enabled!=enable.Value)throw new Exception("Планировщик не подтвердил изменение.");
        }
        return new State{Enabled=(bool)job.Enabled,Running=(int)job.State==4,Next=(DateTime)job.NextRunTime};
    }
    static string RecentLog(int count) {
        if(!File.Exists(LogPath)) return "";
        using(var s=new FileStream(LogPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
            if(s.Length>50000) s.Seek(-50000,SeekOrigin.End);
            using(var reader=new StreamReader(s,Encoding.UTF8)){
                var all=reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
                return String.Join(Environment.NewLine,all.Skip(Math.Max(0,all.Length-count)));
            }
        }
    }
    static string Describe(State state, DateTime now) {
        if(Chat=="")return "Сначала укажите группу и автора в настройках";
        if(!state.Enabled) return "Включить проверки по будням";
        string last=RecentLog(1);
        bool today=last.StartsWith(now.ToString("yyyy-MM-dd"));
        if(today && (last.Contains("Telegram показал галочку") || last.Contains("Уже есть отметка")))
            return "Сегодня ответ «Приступил» подтверждён";
        if(!state.Running && today && (last.Contains("Голос не отправлен") ||
           last.Contains("Проверьте") || last.Contains("попытка уже была") || last.Contains("Пропуск.")))
            return "Проверьте результат за сегодня в журнале";
        if(state.Running) {
            if(today) {
                var m=Regex.Match(last,@"запланирован на (\d\d:\d\d:\d\d)");
                if(m.Success) return String.CompareOrdinal(now.ToString("HH:mm:ss"),m.Groups[1].Value)<0
                    ? "Опрос найден · Ответ в "+m.Groups[1].Value+" МСК" : "Проверяю ответ в Telegram…";
                if(last.Contains("переднем плане") || last.Contains("перекрыт") || last.Contains("за пределами"))
                    return "Откройте Telegram и покажите опрос на экране";
                if(last.Contains("Не удалось проверить чат") && now.Hour*60+now.Minute<To)
                    return "Чат недоступен · Повтор в "+NextCheck(now).ToString("HH:mm")+" МСК";
                if(last.Contains("Не удалось")) return "Ошибка проверки · Подробности в журнале";
                if(last.Contains("пока не найден") && SearchTime(now) && now.Hour*60+now.Minute<To)
                    return "Следующая проверка в "+NextCheck(now).ToString("HH:mm")+" МСК";
            }
            return "Проверяю опрос в Telegram…";
        }
        DateTime date=state.Next;
        if(date.Year<2000) return "Расписание включено · По будням";
        var msk=TimeZoneInfo.ConvertTime(date,Moscow);
        var when=msk.Date==now.Date?"сегодня":msk.Date==now.Date.AddDays(1)?"завтра":msk.ToString("d MMMM",CultureInfo.GetCultureInfo("ru-RU"));
        return "Следующая проверка "+when+" в "+msk.ToString("HH:mm")+" МСК";
    }
    static System.Windows.Media.Brush Ink(string hex) {
        var b=(System.Windows.Media.SolidColorBrush)new System.Windows.Media.BrushConverter().ConvertFromString(hex);
        b.Freeze(); return b;
    }
    class Panel {
        public System.Windows.Window win;
        Button power,check,history;
        TextBlock caption,status,next,checkText;
        DispatcherTimer clock;
        State current;
        bool waiting,testing;
        T Element<T>(string name) where T:class {return (T)win.FindName(name);}
        public Panel() {
            win=(System.Windows.Window)System.Windows.Markup.XamlReader.Parse(Layout);
            var screen=System.Windows.SystemParameters.WorkArea;
            if(screen.Height<690) {
                win.Height=Math.Max(330,screen.Height-20);
                win.Width=16+(win.Height-40)*488/622;
            }
            caption=Element<TextBlock>("Caption");status=Element<TextBlock>("Status");next=Element<TextBlock>("Next");
            power=Element<Button>("Switch");check=Element<Button>("Test");history=Element<Button>("History");checkText=Element<TextBlock>("TestText");
            var ticks=Element<System.Windows.Controls.Canvas>("Ticks");
            var ink=Ink("#B1CEF2"); var strong=Ink("#609CEC");
            for(int i=0;i<60;i++) {
                double a=i*Math.PI/30.0; double len=i%5==0?10:4;
                ticks.Children.Add(new System.Windows.Shapes.Line {
                    X1=110+99*Math.Sin(a),Y1=110-99*Math.Cos(a),
                    X2=110+(99-len)*Math.Sin(a),Y2=110-(99-len)*Math.Cos(a),
                    StrokeThickness=i%5==0?2:1,Stroke=i%5==0?strong:ink
                });
            }
            Details();Element<Button>("Options").Click+=delegate {Settings();};
            power.Click+=delegate {if(Chat==""){Settings();return;} Refresh(current==null?(bool?)null:!current.Enabled,true);};
            check.Click+=delegate {Diagnose();};
            history.Click+=delegate {ShowLog();};
            power.MouseEnter+=delegate {Scale(1.035);};
            power.MouseLeave+=delegate {Scale(1);};
            power.PreviewMouseLeftButtonDown+=delegate {Scale(.96);};
            power.PreviewMouseLeftButtonUp+=delegate {Scale(1.035);};
            clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
            clock.Tick+=delegate {if(win.WindowState!=System.Windows.WindowState.Minimized) Refresh(null,false);};
            win.Closed+=delegate {clock.Stop();};
            win.Loaded+=delegate {Refresh(null,false);clock.Start();};
        }
        void Details(){
            Element<TextBlock>("GroupTitle").Text=Chat==""?"Практика":Chat;
            Element<TextBlock>("Range").Text=Display(From)+" – "+Display(To)+" МСК";
            Element<TextBlock>("Interval").Text="Раз в "+Step+" мин";
            Element<TextBlock>("Delay").Text="«Приступил» через "+Low+"–"+High+" мин";
        }
        void Settings(){
            if(waiting || testing)return;
            if(current!=null && current.Enabled){
                System.Windows.MessageBox.Show(win,"Сначала нажмите «Остановить скрипт». После сохранения запустите его снова.","Настройки");
                return;
            }
            var stack=new System.Windows.Controls.StackPanel {Margin=new System.Windows.Thickness(24,16,24,16)};
            var dlg=new System.Windows.Window {Title="Настройки · МСК",Owner=win,Width=428,SizeToContent=System.Windows.SizeToContent.Height,
                WindowStartupLocation=System.Windows.WindowStartupLocation.CenterOwner,Background=Ink("#F5F8FE"),FontSize=14,
                MaxHeight=System.Windows.SystemParameters.WorkArea.Height-20,
                Content=new System.Windows.Controls.ScrollViewer {Content=stack,VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto}};
            var values=Values();
            var fields=new List<System.Windows.Controls.TextBox>();
            string[] names={"Название группы в Telegram","Полное имя автора опроса","Начало поиска · ЧЧ:ММ","Последняя проверка · ЧЧ:ММ","Интервал проверок · 1–120 мин","Минимальная задержка · 0–60 мин","Максимальная задержка · 0–60 мин"};
            for(int i=0;i<names.Length;i++){
                stack.Children.Add(new TextBlock{Text=names[i],Margin=new System.Windows.Thickness(0,6,0,4),Foreground=Ink("#425779")});
                var box=new System.Windows.Controls.TextBox {Text=values[i],MaxLength=100,Padding=new System.Windows.Thickness(8,5,8,5),
                    BorderBrush=Ink("#D4DFED"),Foreground=Ink("#132842")};
                stack.Children.Add(box); fields.Add(box);
            }
            var save=new Button {Content="Сохранить",Background=Ink("#166DE5"),Foreground=Ink("#FFFFFF"),Height=40,
                BorderThickness=new System.Windows.Thickness(0),Margin=new System.Windows.Thickness(0,18,0,4),IsDefault=true};
            save.Click+=delegate {
                try{
                    ParseSettings(fields.Select(b=>b.Text.Trim()).ToArray());
                    File.WriteAllLines(Config,Values(),Encoding.UTF8);
                    Details();dlg.Close();Refresh(null,false);
                }catch(Exception e){
                    if(values[0]!="")ParseSettings(values);else {Chat="";Author="";}
                    System.Windows.MessageBox.Show(dlg,e.Message,"Проверьте настройки");
                }
            };
            stack.Children.Add(save);
            dlg.ShowDialog();
        }
        void Scale(double amount) {
            if(!System.Windows.SystemParameters.ClientAreaAnimation) return;
            var t=(System.Windows.Media.ScaleTransform)Element<System.Windows.Controls.Grid>("Dial").RenderTransform;
            var a=new System.Windows.Media.Animation.DoubleAnimation(amount,TimeSpan.FromMilliseconds(125));
            t.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty,a);
            t.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty,a);
        }
        public void Paint(State state,string subtitle) {
            current=state;
            bool on=state!=null && state.Enabled;
            status.Text=state==null?"Нет связи":on?(state.Running?"Работает":"Включён"):"Выключен";
            status.Foreground=Ink(on?"#0B714E":"#51617C");
            Element<System.Windows.Shapes.Ellipse>("Dot").Fill=Ink(on?"#11A46F":"#7486A1");
            Element<System.Windows.Controls.Border>("Badge").Background=Ink(on?"#DCF6EB":"#E6ECF5");
            Element<System.Windows.Shapes.Rectangle>("StopShape").Visibility=on?Vis.Visible:Vis.Collapsed;
            Element<System.Windows.Shapes.Path>("PlayShape").Visibility=on?Vis.Collapsed:Vis.Visible;
            Element<TextBlock>("Busy").Visibility=Vis.Collapsed;
            caption.Text=state==null?"Повторить проверку":on?"Остановить скрипт":"Запустить скрипт";
            System.Windows.Automation.AutomationProperties.SetName(power,caption.Text);
            power.ToolTip=state==null?"Обновить статус":on?"Остановить текущую проверку и отключить автозапуск":"Включить автоматический ответ по будням";
            next.Text=subtitle;
            power.IsEnabled=true;
        }
        async void Refresh(bool? change,bool manual) {
            if(waiting)return;
            waiting=true;
            if(change.HasValue) {power.IsEnabled=false;next.Text=change.Value?"Включаю расписание…":"Останавливаю…";}
            try {
                var state=await System.Threading.Tasks.Task.Run(()=>Scheduler(change));
                Paint(state,Describe(state,Now));
            } catch(Exception e) {
                Paint(null,"Планировщик Windows недоступен");
                if(manual) System.Windows.MessageBox.Show(win,e.Message,"Не удалось проверить расписание");
            } finally {waiting=false;}
        }
        async void Diagnose() {
            if(testing)return;
            testing=true;check.IsEnabled=false;checkText.Text="Проверяю…";
            string result;
            try {result=await System.Threading.Tasks.Task.Run(()=>Check());}
            catch(Exception e){result=e.Message;}
            finally {testing=false;check.IsEnabled=true;checkText.Text="Проверить Telegram";}
            if(win.IsVisible) System.Windows.MessageBox.Show(win,result,"Проверка Telegram без голосования");
        }
        void ShowLog() {
            var box=new System.Windows.Controls.TextBox{IsReadOnly=true,TextWrapping=System.Windows.TextWrapping.Wrap,VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto,
                Background=Ink("#F8FAFE"),BorderThickness=new System.Windows.Thickness(0),Padding=new System.Windows.Thickness(20),FontSize=14,Foreground=Ink("#192F4C")};
            var dialog=new System.Windows.Window{Owner=win,Title="Журнал практики · МСК",WindowStartupLocation=System.Windows.WindowStartupLocation.CenterOwner,
                Width=Math.Min(620,System.Windows.SystemParameters.WorkArea.Width-32),Height=Math.Min(420,System.Windows.SystemParameters.WorkArea.Height-32),Content=box};
            Action refresh=delegate {
                try {string s=RecentLog(150);if(s=="")s="Записей пока нет.";if(s!=box.Text){box.Text=s;box.ScrollToEnd();}}
                catch(IOException) {box.Text="Журнал обновляется…";}
            };
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
            timer.Tick+=delegate {refresh();}; dialog.Loaded+=delegate{refresh();timer.Start();};
            dialog.Closed+=delegate {timer.Stop();};dialog.ShowDialog();
        }
    }
    static void Desktop() {
        var app=new System.Windows.Application();
        var panel=new Panel();
        app.Run(panel.win);
    }
    [MTAThread]
    static int Main(string[] args) {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        bool run=args.Length==1 && args[0]=="--run";
        try {
            if(File.Exists(Config))ParseSettings(File.ReadAllLines(Config));
            if(!run) {
                var thread=new Thread(delegate() {try {Desktop();}catch(Exception e){System.Windows.Forms.MessageBox.Show(e.Message,"Практика");}});
                thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
                return 0;
            }
            bool first;
            using(var guard=new Mutex(true,@"Local\AvtoOprossMorning",out first)) {
                if(first) Run();
            }
            return 0;
        } catch(Exception e) {
            if(run) Log("Ошибка: "+e.Message);
            else System.Windows.Forms.MessageBox.Show(e.Message,"Практика");
            return 1;
        }
    }
}




