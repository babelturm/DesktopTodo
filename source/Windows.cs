using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DesktopTodo
{
    public sealed class WindowRecord
    {
        public string Id {get;set;} public int Number {get;set;} public bool IsOpen {get;set;}
        public string ListId {get;set;} public int X {get;set;} public int Y {get;set;}
        public int Width {get;set;} public int Height {get;set;} public bool GeometryLocked {get;set;}
        public WindowRecord() {ListId=ListSchema.DefaultId;X=Y=int.MinValue;Width=380;Height=560;}
    }
    public sealed class WindowIndex
    {
        public int Version {get;set;} public List<WindowRecord> Windows {get;set;}
        public WindowIndex() {Version=2;Windows=new List<WindowRecord>();}
    }
    sealed class WindowCatalog
    {
        static readonly JavaScriptSerializer Json=new JavaScriptSerializer();readonly string path;
        public WindowIndex State {get;private set;}
        public WindowCatalog(string directory)
        {
            path=Path.Combine(directory,"views.json");
            if(!File.Exists(path) && !File.Exists(path+".bak")) {State=new WindowIndex();State.Windows.Add(new WindowRecord{Id="main",Number=1,IsOpen=true});return;}
            try {State=Decode(File.ReadAllText(path,Encoding.UTF8));}
            catch
            {
                if(!File.Exists(path+".bak")) throw new InvalidDataException("无法读取列表窗口设置，原文件已保留。");
                State=Decode(File.ReadAllText(path+".bak",Encoding.UTF8));
                if(File.Exists(path)) File.Copy(path,path+".corrupt-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"),false);
                File.Copy(path+".bak",path,true);
            }
        }
        public static WindowIndex Decode(string text)
        {
            var state=Json.Deserialize<WindowIndex>(text);Guid guid;
            if(state==null || state.Version!=2 || state.Windows==null || state.Windows.Count==0 || state.Windows.Count(w=>w!=null && w.Id=="main")!=1) throw new InvalidDataException("列表窗口设置格式不正确。");
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var numbers=new HashSet<int>();
            foreach(var w in state.Windows)
                if(w==null || w.Number<1 || !numbers.Add(w.Number) || !ids.Add(w.Id) || string.IsNullOrEmpty(w.ListId) || w.Width<320 || w.Width>760 || w.Height<390 || w.Height>1400 || (w.Id!="main" && !Guid.TryParseExact(w.Id,"N",out guid))) throw new InvalidDataException("列表窗口设置包含无效条目。");
            return state;
        }
        public void Change(Action<WindowIndex> change)
        {
            var next=Decode(Json.Serialize(State));change(next);Decode(Json.Serialize(next));
            byte[] bytes=new UTF8Encoding(false).GetBytes(Json.Serialize(next));string temp=path+".tmp";
            using(var file=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough)) {file.Write(bytes,0,bytes.Length);file.Flush(true);}
            if(File.Exists(path)) File.Replace(temp,path,path+".bak",true);else File.Move(temp,path);State=next;
        }
        public void SetOpen(string id,bool open) {Change(s=>s.Windows.Single(w=>w.Id==id).IsOpen=open);}
    }
    sealed class WindowSession
    {
        public readonly string Id;public readonly int Number;public readonly Store Store;public readonly TaskService Service;
        readonly WindowCatalog catalog;public TodoForm Form;
        public WindowSession(WindowRecord record,Store store,TaskService service,WindowCatalog catalog)
        {Id=record.Id;Number=record.Number;Store=store;Service=service;this.catalog=catalog;}
        public WindowRecord Record {get{return catalog.State.Windows.Single(w=>w.Id==Id);}}
        public string ListId {get{return Service.State.Lists.Any(l=>l.Id==Record.ListId) ? Record.ListId : Service.State.Lists[0].Id;}}
        public string Caption {get{return Service.State.Lists.Single(l=>l.Id==ListId).Name;}}
    }
    sealed class DesktopApplicationContext : ApplicationContext
    {
        readonly string directory;readonly bool testMode;readonly List<WindowSession> sessions=new List<WindowSession>();
        readonly NotifyIcon tray=new NotifyIcon();readonly Control dispatcher=new Control();
        readonly System.Windows.Forms.Timer reminders=new System.Windows.Forms.Timer();readonly Icon icon=NotificationIcon.CreateIcon(32);
        Store store;TaskService service;WindowCatalog catalog;WindowsReminderNotifications notifications;
        bool disposed,refreshQueued;float scale;DateTimeOffset retryAfter;
        public bool IsShuttingDown {get;private set;}
        public IEnumerable<WindowSession> Sessions {get{return sessions;}}
        public WindowCatalog Catalog {get{return catalog;}}
        public TaskService Service {get{return service;}}
        public Size MinimumWindowSize {get{return new Size(D(320),D(390));}}
        public Size MaximumWindowSize {get{return new Size(D(760),D(1400));}}
        int D(int n) {return (int)Math.Round(n*scale);}
        IEnumerable<Rectangle> Areas {get{return Screen.AllScreens.Select(s=>s.WorkingArea);}}
        IEnumerable<Rectangle> Occupied(string except) {return sessions.Where(s=>s.Id!=except && s.Form!=null && !s.Form.IsDisposed && s.Form.Visible).Select(s=>s.Form.Bounds);}
        public DesktopApplicationContext(string dataDirectory,bool testMode=false)
        {
            directory=Path.GetFullPath(dataDirectory);this.testMode=testMode;
            try
            {
                store=new Store(directory);service=new TaskService(store);catalog=new WindowCatalog(directory);dispatcher.Handle.ToInt64();
                using(var graphics=Graphics.FromHwnd(dispatcher.Handle)) scale=graphics.DpiX/96F;
                RepairListReferences();
                foreach(var record in catalog.State.Windows.OrderBy(w=>w.Number)) sessions.Add(new WindowSession(record,store,service,catalog));
                service.Changed+=SharedChanged;
                tray.Icon=icon;tray.Text="桌面待办 · 列表窗口";tray.Visible=!testMode;
                var menu=new ModernMenu(scale);PopulateTrayMenu(menu);menu.Opening+=delegate {foreach(var item in menu.Items.Cast<ToolStripItem>().ToArray()) item.Dispose();menu.Items.Clear();PopulateTrayMenu(menu);};
                tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate {Safely(ShowOpenWindows);};
                var ids=catalog.State.Windows.Where(w=>w.IsOpen).Select(w=>w.Id).ToArray();if(ids.Length==0) ids=new[]{"main"};
                foreach(string id in ids)
                    try {ShowWindow(id);} catch(InvalidOperationException) {catalog.SetOpen(id,false);}
                if(!sessions.Any(s=>s.Form!=null)) ShowWindow("main");
                reminders.Interval=1000;reminders.Tick+=delegate {PollReminders();};if(!testMode) reminders.Start();
                if(!testMode)
                {
                    try {new StartupService(new RegistryStartupStore(),Application.ExecutablePath).UpdatePathIfEnabled();}catch(Exception ex) {Report(ex.Message);}
                    try {EnsureNotifications();}catch(Exception ex) {Report(ex.Message);}
                }
            }
            catch {Dispose();throw;}
        }
        void RepairListReferences()
        {
            if(catalog.State.Windows.Any(w=>!service.State.Lists.Any(l=>l.Id==w.ListId)))
                catalog.Change(s=> {foreach(var w in s.Windows) if(!service.State.Lists.Any(l=>l.Id==w.ListId)) w.ListId=service.State.Lists[0].Id;});
        }
        Rectangle Place(WindowRecord record,string except)
        {
            var area=Screen.PrimaryScreen.WorkingArea;
            var request=new Rectangle(record.X==int.MinValue ? area.Right-D(record.Width)-D(20) : record.X,record.Y==int.MinValue ? area.Top+D(20) : record.Y,D(record.Width),D(record.Height));
            Rectangle placed;
            if(!WindowPlacement.FindSized(request,new Size(D(320),D(390)),Areas,Occupied(except),D(10),out placed)) throw new InvalidOperationException("桌面空间不足，无法放下另一个清单窗口。请先缩小或关闭一个窗口。");
            return placed;
        }
        void SavePlacement(WindowIndex index,string id,Rectangle bounds)
        {var r=index.Windows.Single(w=>w.Id==id);r.X=bounds.X;r.Y=bounds.Y;r.Width=Math.Max(320,Math.Min(760,(int)Math.Round(bounds.Width/scale)));r.Height=Math.Max(390,Math.Min(1400,(int)Math.Round(bounds.Height/scale)));}
        public Rectangle ConstrainWindowBounds(string id,Rectangle proposed,Rectangle previous)
        {Rectangle result;return WindowPlacement.Find(proposed,Areas,Occupied(id),D(10),out result) ? result : previous;}
        public void SaveGeometry(string id,Rectangle bounds) {catalog.Change(s=>SavePlacement(s,id,bounds));}
        public void SetPinned(string id,bool pinned) {catalog.Change(s=>s.Windows.Single(w=>w.Id==id).GeometryLocked=pinned);}
        public void SelectList(string id,string listId)
        {if(!service.State.Lists.Any(l=>l.Id==listId)) throw new ArgumentException("列表已不存在。");if(catalog.State.Windows.Single(w=>w.Id==id).ListId!=listId) catalog.Change(s=>s.Windows.Single(w=>w.Id==id).ListId=listId);}
        public WindowSession CreateWindow(TodoForm source=null,string listId=null)
        {
            if(listId==null) listId=service.State.Lists.Where(l=>!sessions.Any(s=>s.Form!=null && s.ListId==l.Id)).Select(l=>l.Id).FirstOrDefault() ?? service.State.Lists[0].Id;
            if(!service.State.Lists.Any(l=>l.Id==listId)) throw new ArgumentException("请选择已有列表。");
            var existing=sessions.FirstOrDefault(s=>s.ListId==listId && s.Form!=null) ?? sessions.FirstOrDefault(s=>s.ListId==listId);
            if(existing!=null) {ShowWindow(existing.Id);return existing;}
            var record=new WindowRecord{Id=Guid.NewGuid().ToString("N"),Number=catalog.State.Windows.Max(w=>w.Number)+1,IsOpen=true,ListId=listId};
            if(source!=null) {record.X=source.Left;record.Y=source.Top;}
            Rectangle placed=Place(record,null);
            catalog.Change(s=> {s.Windows.Add(record);SavePlacement(s,record.Id,placed);});
            var session=new WindowSession(record,store,service,catalog);sessions.Add(session);ShowWindow(session.Id);return session;
        }
        public void ChooseWindow(TodoForm source=null)
        {
            if(source!=null && !source.SaveWindowDraft()) return;
            string initial=service.State.Lists.Where(l=>!sessions.Any(s=>s.Form!=null && s.ListId==l.Id)).Select(l=>l.Id).FirstOrDefault() ?? service.State.Lists[0].Id;
            using(var picker=new ListPickerDialog("新建列表窗口",service.State.Lists,initial,"选择要同时追踪的列表。已打开的列表会定位到现有窗口。","打开窗口"))
            {picker.TopMost=true;var result=source==null ? picker.ShowDialog() : source.ShowWindowPicker(picker);if(result==DialogResult.OK) CreateWindow(source,picker.SelectedId);}
        }
        public void ShowWindow(string id)
        {
            var session=sessions.Single(s=>s.Id==id);
            if(session.Form!=null && !session.Form.IsDisposed) {session.Form.ShowWindowOnDesktop();return;}
            Rectangle placed=Place(session.Record,id);catalog.Change(s=> {s.Windows.Single(w=>w.Id==id).IsOpen=true;SavePlacement(s,id,placed);});
            var form=new TodoForm(store,testMode ? Path.Combine(directory,"view-"+id+".json") : null,false,null,this,session);
            session.Form=form;form.FormClosed+=delegate {session.Form=null;};form.PrepareView(placed);form.Show();
        }
        public void MarkWindowClosed(string id) {if(!IsShuttingDown) catalog.SetOpen(id,false);}
        void ShowOpenWindows()
        {var ids=sessions.Where(s=>s.Form!=null && !s.Form.IsDisposed).Select(s=>s.Id).ToArray();if(ids.Length==0) {ChooseWindow();return;}foreach(string id in ids) ShowWindow(id);}
        internal void PopulateTrayMenu(ModernMenu menu)
        {
            menu.AddCommand("新建窗口",MenuGlyph.Plus,delegate {Safely(delegate {ChooseWindow();});});
            var opened=sessions.Where(s=>s.Form!=null && !s.Form.IsDisposed).OrderBy(s=>s.Number).ToArray();
            menu.AddCommand("显示已打开的列表窗口",MenuGlyph.Position,delegate {Safely(ShowOpenWindows);}).Enabled=opened.Length>0;
            if(opened.Length>0) menu.AddDivider();
            foreach(var session in opened)
            {string id=session.Id;menu.AddCommand(session.Caption,MenuGlyph.List,delegate {Safely(delegate {ShowWindow(id);});});}
            menu.AddDivider();menu.AddCommand("打开数据目录",MenuGlyph.Folder,delegate {System.Diagnostics.Process.Start("explorer.exe",directory);});menu.AddCommand("退出软件",MenuGlyph.Exit,delegate {RequestExit();});
        }
        void Safely(Action action) {try {action();}catch(Exception ex) {MessageBox.Show(ex.Message,"桌面待办");}}
        public bool RequestExit()
        {foreach(var s in sessions) if(s.Form!=null && !s.Form.SaveWindowDraft()) return false;CloseWindows();ExitThread();return true;}
        void CloseWindows() {IsShuttingDown=true;foreach(var s in sessions.ToArray()) if(s.Form!=null && !s.Form.IsDisposed) s.Form.CloseForApplication();}
        void Queue(Action action) {if(!disposed) try {dispatcher.BeginInvoke((Action)delegate {if(!disposed) action();});}catch(InvalidOperationException) {}}
        void SharedChanged(object sender,EventArgs e)
        {
            if(refreshQueued || disposed) return;refreshQueued=true;
            Queue(delegate {refreshQueued=false;try {RepairListReferences();}catch(Exception ex) {Report(ex.Message);}foreach(var s in sessions.ToArray()) if(s.Form!=null) s.Form.SharedDataChanged();});
        }
        void EnsureNotifications()
        {
            if(testMode) throw new InvalidOperationException("测试模式不会发送真实通知。");
            if(notifications==null) notifications=new WindowsReminderNotifications(Application.ExecutablePath,directory,
                argument=>Queue(delegate {ActivateTask(NotificationPayload.TaskId(argument));}),
                (id,when,error)=>Queue(delegate {if(id!=null) ReminderDelivery.Requeue(service,id,when);Report(error);}));
        }
        public void SendTestNotification() {EnsureNotifications();notifications.SendTest();}
        public void ActivateTask(string id)
        {
            if(id==null) {ShowOpenWindows();return;}var task=service.State.Tasks.FirstOrDefault(t=>t.Id==id);if(task==null) return;
            WindowSession target;
            try {target=CreateWindow(null,task.ListId);}
            catch(InvalidOperationException)
            {target=sessions.FirstOrDefault(s=>s.Form!=null);if(target==null || !target.Form.SaveWindowDraft()) return;SelectList(target.Id,task.ListId);}
            target.Form.OpenWindowTask(id);
        }
        void Report(string error) {retryAfter=DateTimeOffset.UtcNow.AddMinutes(1);foreach(var s in sessions) if(s.Form!=null) s.Form.ReportWindowNotice(error);}
        void PollReminders()
        {
            var now=DateTimeOffset.UtcNow;if(now<retryAfter || service.DueReminders(now).Count==0) return;
            try {EnsureNotifications();ReminderDelivery.Dispatch(service,notifications,now);}catch(Exception ex) {Report(ex.Message);}
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing && !disposed)
            {
                disposed=true;reminders.Stop();reminders.Dispose();CloseWindows();if(service!=null) service.Changed-=SharedChanged;
                if(notifications!=null) notifications.Dispose();tray.Visible=false;if(tray.ContextMenuStrip!=null) tray.ContextMenuStrip.Dispose();tray.Dispose();icon.Dispose();dispatcher.Dispose();if(store!=null) store.Dispose();
            }
            base.Dispose(disposing);
        }
    }
    sealed partial class TodoForm
    {
        string CurrentListId {get{return windowSession==null ? service.State.SelectedListId : windowSession.ListId;}}
        bool GeometryLocked {get{return windowSession==null ? service.State.GeometryLocked : windowSession.Record.GeometryLocked;}}
        void SelectCurrentList(string id) {if(application==null) service.SelectList(id);else application.SelectList(windowSession.Id,id);}
        internal bool SaveWindowDraft() {return SaveDetailDraft();}
        internal void ShowWindowOnDesktop() {ShowOnDesktop();}
        internal void OpenWindowTask(string id) {OpenDetail(id);}
        internal void ReportWindowNotice(string text) {message=text;RenderTasks();}
        internal void CloseForApplication() {Close();}
        internal DialogResult ShowWindowPicker(Form picker) {return ShowUtilityDialog(picker);}
        internal void PrepareView(Rectangle bounds) {Bounds=bounds;LayoutUi();RenderTasks();}
        internal void SharedDataChanged()
        {
            if(IsDisposed) return;
            if(detailId!=null)
            {
                var task=service.State.Tasks.FirstOrDefault(t=>t.Id==detailId);
                if(task==null) ReturnFromDeletedDetail();
                else if(!detailDirty && DetailSnapshot(task)!=detailSnapshot) {SelectCurrentList(task.ListId);RefreshDetails();}
            }
            RenderTasks();UpdateCountdownCaption();
        }
        void NewWindow() {if(application!=null) try {application.ChooseWindow(this);}catch(Exception ex) {MessageBox.Show(ex.Message,"无法打开列表窗口");}}
    }
    class WindowCloseButton : FlatButton
    {
        public WindowCloseButton() : base("","关闭此窗口") { }
        protected override void OnPaint(PaintEventArgs e)
        {base.OnPaint(e);float r=Math.Min(Width,Height)*.17F,x=Width/2F,y=Height/2F;using(var pen=new Pen(ForeColor,Math.Max(1.3F,e.Graphics.DpiX/96F))) {e.Graphics.DrawLine(pen,x-r,y-r,x+r,y+r);e.Graphics.DrawLine(pen,x-r,y+r,x+r,y-r);}}
    }
}
