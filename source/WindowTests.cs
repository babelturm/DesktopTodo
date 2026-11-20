using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DesktopTodo
{
    static class WindowTests
    {
        public static void Run(Action<bool,string> check,string directory)
        {
            Directory.CreateDirectory(directory);var catalog=new WindowCatalog(directory);
            string second=Guid.NewGuid().ToString("N");catalog.Change(s=>s.Windows.Add(new WindowRecord{Id=second,Number=2,IsOpen=true,ListId="month",X=30,Y=40,GeometryLocked=true}));
            catalog.SetOpen(second,false);var reloaded=new WindowCatalog(directory);
            check(reloaded.State.Windows.Count==2 && reloaded.State.Windows.Single(w=>w.Id==second).ListId=="month" && reloaded.State.Windows.Single(w=>w.Id==second).GeometryLocked && !reloaded.State.Windows.Single(w=>w.Id==second).IsOpen,"view index persists selected list, geometry pin and closed state independently");
            string frozen=new JavaScriptSerializer().Serialize(catalog.State);Directory.CreateDirectory(Path.Combine(directory,"views.json.tmp"));bool failed=false;
            try {catalog.SetOpen(second,true);}catch(IOException) {failed=true;}catch(UnauthorizedAccessException) {failed=true;}
            check(failed && new JavaScriptSerializer().Serialize(catalog.State)==frozen && !new WindowCatalog(directory).State.Windows.Single(w=>w.Id==second).IsOpen,"failed view-index save preserves memory and disk");Directory.Delete(Path.Combine(directory,"views.json.tmp"));
            File.WriteAllText(Path.Combine(directory,"views.json"),"broken");var recovered=new WindowCatalog(directory);
            check(recovered.State.Windows.Count==2 && Directory.GetFiles(directory,"views.json.corrupt-*").Length==1,"view index recovers a valid backup without discarding the damaged original");
            bool invalid=false;try {WindowCatalog.Decode("{\"Version\":2,\"Windows\":[{\"Id\":\"main\",\"Number\":1},{\"Id\":\"../outside\",\"Number\":2}]}");}catch(InvalidDataException) {invalid=true;}check(invalid,"view identifiers cannot contain directory traversal");
            bool future=false;try {WindowCatalog.Decode("{\"Version\":99,\"Windows\":[]}");}catch(InvalidDataException) {future=true;}check(future,"future view-index versions are rejected");
            Rectangle found;var area=new Rectangle(0,0,1400,900);var first=new Rectangle(700,20,500,600);
            check(WindowPlacement.Find(first,new[]{area},new[]{first},12,out found) && !Rectangle.Inflate(first,12,12).IntersectsWith(found) && area.Contains(found),"new view finds a nearby free position with a gap");
            check(!WindowPlacement.Find(new Rectangle(0,0,600,800),new[]{new Rectangle(0,0,600,800)},new[]{new Rectangle(0,0,600,800)},10,out found),"full desktop refuses another overlapping view");
            check(WindowPlacement.FindSized(new Rectangle(0,0,800,800),new Size(320,390),new[]{new Rectangle(0,0,900,800)},new[]{new Rectangle(0,0,500,800)},10,out found) && found.Width==320 && !found.IntersectsWith(new Rectangle(0,0,500,800)),"placement may shrink only the new view to fit remaining space");
            check(WindowPlacement.Find(new Rectangle(-1500,30,400,500),new[]{new Rectangle(-1600,0,1600,900),area},new Rectangle[0],10,out found) && found.Left<0,"placement supports monitors with negative coordinates");
            check(WindowPlacement.Find(new Rectangle(100,100,500,600),new[]{area},new[]{first},10,out found) && found==new Rectangle(100,100,500,600),"unobstructed dragging retains the requested location");
            var blocked=new List<Rectangle>();bool all=true;for(int i=0;i<8;i++) {Rectangle p;if(!WindowPlacement.Find(new Rectangle(20,20,320,390),new[]{new Rectangle(0,0,1600,1200)},blocked,10,out p)) {all=false;break;}if(blocked.Any(b=>Rectangle.Inflate(b,10,10).IntersectsWith(p))) all=false;blocked.Add(p);}check(all,"multiple restored views fit without overlaps");
            using(var store=new Store(Path.Combine(directory,"shared")))
            {
                var service=new TaskService(store);int changes=0;service.Changed+=delegate {changes++;};service.AddToList("本月目标任务","month");string id=service.State.Tasks.Single().Id;
                check(service.State.Tasks.Single().ListId=="month" && service.State.SelectedListId=="today","adding from a view targets its explicit list without changing global legacy selection");
                service.AddStep(id,"共享步骤");service.Settings(s=>s.Tasks.Single().StepsExpanded=true);service.ToggleStep(id,service.State.Tasks.Single().Steps.Single().Id);service.Undo();
                check(changes==5 && service.State.Tasks.Single().StepsExpanded && !service.State.Tasks.Single().Steps.Single().Done,"shared change notifications cover add, steps, presentation, completion and undo");
                service.Delete(id);check(changes==6 && !service.State.Tasks.Any(),"permanent deletion notifies all shared views");
                bool orphan=false;try {service.AddToList("不会保存","missing");}catch(ArgumentException) {orphan=true;}check(orphan && !service.State.Tasks.Any(),"missing explicit list cannot receive a task");
            }
            var zone=TimeZoneInfo.CreateCustomTimeZone("Test +08",TimeSpan.FromHours(8),"Test +08","Test +08");var now=new DateTimeOffset(2026,10,30,9,0,0,TimeSpan.FromHours(8));
            check(TaskMetadataPresentation.ReminderText(now.AddHours(8).AddMinutes(15),now,zone)=="17:15","today reminder displays exact 24-hour time");
            check(TaskMetadataPresentation.ReminderText(new DateTimeOffset(2026,11,2,9,30,0,TimeSpan.FromHours(8)),now,zone)=="11月2日，周一","non-today reminder displays date and weekday");
            check(TaskMetadataPresentation.ReminderText(new DateTimeOffset(2027,1,1,10,0,0,TimeSpan.FromHours(8)),now,zone)=="2027年1月1日，周五","different-year reminder includes its year and weekday");
            check(TaskMetadataPresentation.ReminderText(new DateTimeOffset(2026,10,30,0,30,0,TimeSpan.Zero),now,zone)=="08:30","reminder formatting uses local date after timezone conversion");
            check(TaskMetadataPresentation.ReminderText(now.AddDays(1),now,zone)=="10月31日，周六","a reminder changes from time to date outside today's calendar day");
            var metadata=TaskMetadataPresentation.Build(new Todo{ReminderUtc=now.ToString("o"),Notes="说明",DueDate="2026-11-02"},now);
            check(metadata.Select(i=>i.Glyph).SequenceEqual(new[]{TaskMetaGlyph.Bell,TaskMetaGlyph.Calendar,TaskMetaGlyph.Note}) && metadata.Last().Text=="有备注","metadata includes a bell and a folded-paper note icon before its label");
            using(var font=new Font("Microsoft YaHei UI",8F))
            {var layout=TaskMetaLayout.Create(metadata,font,110,1);check(layout.Height>20 && layout.Items.All(i=>i.Bounds.Right<=110),"narrow metadata wraps complete icon-label groups inside the card");}
        }
    }
    sealed partial class TodoForm
    {
        static Point CenterOf(Rectangle r,int scroll=0) {return new Point(r.X+r.Width/2,r.Y+r.Height/2-scroll);}
        void RunWindowFeatureUiTests(Action<bool,string> check)
        {
            string root=Path.Combine(uiTestDirectory,"shared-window-data"),todayId,monthId;
            using(var seed=new Store(root))
            {var data=new TaskService(seed);data.AddToList("今天的工作安排","today");todayId=data.State.Tasks.Last().Id;data.AddStep(todayId,"整理资料");data.AddStep(todayId,"确认实验记录与设备状态");data.SaveText(todayId,"今天的工作安排","点击备注图标所在的任务可编辑备注");data.SetReminder(todayId,DateTimeOffset.Now.Date.AddHours(17).AddMinutes(30));data.AddToList("准备下月计划","month");monthId=data.State.Tasks.Last().Id;data.SetReminder(monthId,new DateTimeOffset(new DateTime(2026,11,2,9,0,0)));data.SaveText(monthId,"准备下月计划","下月检测安排");}
            string secondId,thirdId;Rectangle saved;
            using(var app=new DesktopApplicationContext(root,true))
            {
                Application.DoEvents();var first=app.Sessions.Single();var one=first.Form;
                check(one.CurrentListId=="today" && one.list.Items.Single().Task.Id==todayId,"first view displays its selected list from the shared task store");
                using(var timer=new System.Windows.Forms.Timer{Interval=30})
                {
                    timer.Tick+=delegate {var picker=Application.OpenForms.OfType<ListPickerDialog>().FirstOrDefault();if(picker==null) return;timer.Stop();picker.ListButtons["month"].PerformClick();picker.ConfirmButton.PerformClick();};timer.Start();
                    using(var menu=one.BuildAppMenu()) menu.Items.OfType<ModernMenuItem>().Single(i=>i.Text=="新建窗口").PerformClick();
                }
                Application.DoEvents();var second=app.Sessions.Single(s=>s.Id!="main");secondId=second.Id;var two=second.Form;
                check(app.Sessions.Count()==2 && one.service==two.service && first.Store==second.Store && app.Service.State.Lists.Count==3,"new window selects an existing list and shares exactly one task service without creating a list");
                check(one.CurrentListId=="today" && two.CurrentListId=="month" && two.list.Items.Single().Task.Id==monthId,"two windows independently display different existing lists");
                check(!one.Bounds.IntersectsWith(two.Bounds),"new list windows are placed without overlapping");
                var same=app.CreateWindow(one,"month");check(same==second && app.Sessions.Count()==2,"opening an already displayed list reuses its window");
                one.Location=two.Location;check(!one.Bounds.IntersectsWith(two.Bounds),"dragging cannot place a window on top of another view");
                Native.SetWindowPos(one.Handle,IntPtr.Zero,two.Left,two.Top,two.Width,two.Height,0x0014);check(!one.Bounds.IntersectsWith(two.Bounds),"native move and resize requests also avoid overlap");
                one.geometryPin.PerformClick();Rectangle fixedBounds=one.Bounds;two.SetBounds(two.Left,two.Top,Math.Max(two.MinimumSize.Width,two.Width-D(20)),two.Height);
                check(one.GeometryLocked && !two.GeometryLocked && one.Bounds==fixedBounds,"position pin remains a per-window setting with shared task data");one.geometryPin.PerformClick();
                two.input.Text="本月新增任务";two.add.PerformClick();Application.DoEvents();
                check(app.Service.State.Tasks.Last().ListId=="month" && one.list.Items.Count()==1 && two.list.Items.Count()==2,"adding in a view writes to its chosen shared list and leaves another list's view unchanged");
                app.Service.RenameList("month","本月目标（共享）");Application.DoEvents();
                using(var lists=one.BuildListMenu()) check(two.title.Text=="本月目标（共享）" && lists.Items.OfType<ModernMenuItem>().Any(i=>i.Text=="本月目标（共享）"),"renamed lists are immediately available in every window's selector");
                two.SavePreview(Path.Combine(uiTestDirectory,"shared-future.png"));
                one.SwitchList("month");check(one.list.Items.Count()==2 && two.CurrentListId=="month","switching one view does not change another view's selected list");
                two.Run(delegate {two.service.Toggle(monthId);},"完成");Application.DoEvents();
                check(one.list.CompletedCount==1 && two.list.CompletedCount==1,"task completion propagates to every view of the same list");
                two.Run(delegate {two.service.Undo();},"撤销");Application.DoEvents();check(one.list.CompletedCount==0 && two.list.CompletedCount==0,"undo keeps all shared views consistent");
                string added=app.Service.State.Tasks.Last().Id;app.Service.ReorderTask(added,monthId);Application.DoEvents();
                check(one.list.Items.First().Task.Id==added && two.list.Items.First().Task.Id==added,"custom task order propagates to every view of the shared list");
                app.Service.Undo();Application.DoEvents();check(one.list.Items.First().Task.Id==monthId && two.list.Items.First().Task.Id==monthId,"undoing task order synchronizes every shared view");
                one.OpenDetail(monthId);two.OpenDetail(monthId);one.notesInput.Text="另一个窗口刚保存的备注";one.SaveDetailDraft(false);
                two.detailTitleInput.Text="更新后的下月计划";two.SaveDetailDraft(false);
                check(app.Service.State.Tasks.Single(t=>t.Id==monthId).Notes=="另一个窗口刚保存的备注" && app.Service.State.Tasks.Single(t=>t.Id==monthId).Text=="更新后的下月计划","editing a title in one view preserves notes just saved in another view");
                two.detailTitleInput.Text="第二次更新下月计划";two.SaveDetailDraft(false);Application.DoEvents();
                check(two.notesInput.Text=="另一个窗口刚保存的备注" && app.Service.State.Tasks.Single(t=>t.Id==monthId).Notes==two.notesInput.Text,"untouched draft fields synchronize so later saves cannot overwrite newer shared notes");one.CloseDetail();two.CloseDetail();
                one.SwitchList("today");one.list.DispatchPointer(CenterOf(one.list.Items.Single().StepsToggleBounds),MouseButtons.Left);var row=one.list.Items.Single();
                check(row.Steps.Count==2 && !one.detailRoot.Visible,"inline steps expand while staying in the list view");
                one.list.DispatchPointer(CenterOf(row.Steps[0].CheckBounds),MouseButtons.Left);Application.DoEvents();
                check(app.Service.State.Tasks.Single(t=>t.Id==todayId).Steps[0].Done && !app.Service.State.Tasks.Single(t=>t.Id==todayId).Done,"inline completion changes only the selected step in shared data");
                check(row.MetaLayout!=null && row.MetaLayout.Items.Any(i=>i.Value.Glyph==TaskMetaGlyph.Bell) && row.MetaLayout.Items.Any(i=>i.Value.Glyph==TaskMetaGlyph.Note),"main card paints bell and folded-paper note metadata");
                one.OpenDetail(todayId);var editor=one.notesInput;editor.Text="当前窗口尚未提交的备注";app.Service.RenameList("year","年度计划（共享）");Application.DoEvents();
                check(one.notesInput==editor && one.notesInput.Text=="当前窗口尚未提交的备注","refresh from another shared operation does not replace an active draft editor");one.SaveDetailDraft(false);Application.DoEvents();check(one.notesInput==editor,"own autosave does not rebuild detail controls or reset the caret");one.CloseDetail();
                one.OpenDetail(monthId);app.Service.Delete(monthId);Application.DoEvents();check(!one.detailRoot.Visible && !app.Service.State.Tasks.Any(t=>t.Id==monthId),"deleting a shared task closes stale detail pages without saving it back");
                one.SwitchList("today");two.SwitchList("month");
                one.SavePreview(Path.Combine(uiTestDirectory,"shared-today.png"));two.SavePreview(Path.Combine(uiTestDirectory,"shared-month.png"));
                one.SaveBounds();saved=one.Bounds;two.hide.PerformClick();check(second.Form==null && one.Visible && app.Service.State.Lists.Count==3,"X closes only a view and does not delete its shared list");
                using(var trayMenu=new ModernMenu(1)) {app.PopulateTrayMenu(trayMenu);check(trayMenu.Items.OfType<ModernMenuItem>().Where(i=>i.Glyph==MenuGlyph.List).Select(i=>i.Text).SequenceEqual(new[]{first.Caption}) && !trayMenu.Items.Cast<ToolStripItem>().Any(i=>i.Text.Contains("已关闭")),"tray lists only live windows and removes a closed view immediately");}
                var third=app.CreateWindow(one,"year");thirdId=third.Id;Application.DoEvents();check(!one.Bounds.IntersectsWith(third.Form.Bounds) && app.Service.State.Lists.Count==3,"another existing list reuses the freed desktop area without creating data");
                third.Form.hide.PerformClick();app.ShowWindow(secondId);Application.DoEvents();check(second.Form.CurrentListId=="month" && second.Form.list.Items.Count()==1,"reopening a closed view displays current shared data rather than an old snapshot");
                second.Form.hide.PerformClick();one.hide.PerformClick();check(app.Sessions.All(s=>s.Form==null) && !app.IsShuttingDown,"closing every view leaves the shared tray application running");
                using(var trayMenu=new ModernMenu(1)) {app.PopulateTrayMenu(trayMenu);check(!trayMenu.Items.OfType<ModernMenuItem>().Any(i=>i.Glyph==MenuGlyph.List) && !trayMenu.Items.OfType<ModernMenuItem>().Single(i=>i.Glyph==MenuGlyph.Position).Enabled && trayMenu.Items.OfType<ModernMenuItem>().Single(i=>i.Glyph==MenuGlyph.Plus).Enabled,"tray with all views closed has no stale window entries and keeps the list picker available");}
                app.ActivateTask(todayId);Application.DoEvents();check(first.Form!=null && first.Form.detailId==todayId,"notification activation opens a view for the task's shared list");first.Form.CloseDetail();
                check(first.Form.Bounds==saved,"view geometry is restored independently from the shared task data");
                var year=app.CreateWindow(first.Form,"year");Application.DoEvents();check(!year.Form.Bounds.IntersectsWith(first.Form.Bounds),"restored and newly reopened list views remain separate");
            }
            using(var restarted=new DesktopApplicationContext(root,true))
            {
                Application.DoEvents();var first=restarted.Sessions.Single(s=>s.Id=="main");var year=restarted.Sessions.Single(s=>s.Id==thirdId);
                check(first.Form!=null && year.Form!=null && restarted.Sessions.Single(s=>s.Id==secondId).Form==null,"restart restores selected open list views while keeping closed views closed");
                check(first.Service==year.Service && restarted.Service.State.Tasks.Single(t=>t.Id==todayId).Steps[0].Done && restarted.Service.State.Lists.Count==3,"restart reloads one shared list/task collection for all windows");
                check(!first.Form.Bounds.IntersectsWith(year.Form.Bounds),"startup layout does not restore overlapping windows");
                year.Form.hide.PerformClick();restarted.ShowWindow(secondId);Application.DoEvents();var month=restarted.Sessions.Single(s=>s.Id==secondId);restarted.Service.DeleteList("month","today");Application.DoEvents();
                check(month.Form.CurrentListId=="today" && month.Form.list.Items.Count()==restarted.Service.State.Tasks.Count(t=>t.ListId=="today" && !t.Done),"deleting a viewed list redirects its window to a valid shared list without losing moved tasks");
            }
        }
    }
}
