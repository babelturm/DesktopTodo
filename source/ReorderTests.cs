using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace DesktopTodo
{
    static class ReorderTests
    {
        public static void Run(Action<bool,string> check,string directory)
        {
            Directory.CreateDirectory(directory);using(var store=new Store(directory))
            {
                var service=new TaskService(store);foreach(string text in new[]{"A","B","C"}) service.AddToList(text,"today");
                string a=service.State.Tasks[0].Id,b=service.State.Tasks[1].Id,c=service.State.Tasks[2].Id;
                service.Change(s=>s.Tasks.Single(t=>t.Id==c).Important=true);
                check(service.OrderedTasks("today",false).Select(t=>t.Text).SequenceEqual(new[]{"C","A","B"}),"existing lists retain importance and creation ordering until manually rearranged");
                int changes=0;service.Changed+=delegate {changes++;};service.ReorderTask(a,c);
                check(changes==1 && service.OrderedTasks("today",false).Select(t=>t.Text).SequenceEqual(new[]{"A","C","B"}),"manual ordering can place a task above an important task and notifies shared views");
                check(new TaskService(store).OrderedTasks("today",false).Select(t=>t.Text).SequenceEqual(new[]{"A","C","B"}),"manual order survives a data reload");
                service.Undo();check(service.State.Lists.Single(l=>l.Id=="today").TaskOrder==null && service.OrderedTasks("today",false).First().Id==c,"undo restores the previous automatic order");service.ReorderTask(a,c);
                string frozen=Store.Encode(service.State);int count=changes;service.ReorderTask(a,c);
                check(Store.Encode(service.State)==frozen && changes==count,"dropping in the same position performs no save or undo operation");
                service.AddToList("D","today");check(service.OrderedTasks("today",false).Last().Text=="D","new tasks appear at the end of a manually arranged group");
                service.Toggle(b);bool rejected=false;try {service.ReorderTask(a,b);}catch(ArgumentException) {rejected=true;}check(rejected && service.OrderedTasks("today",true).Single().Id==b,"reordering cannot move between pending and completed groups");
                service.AddToList("X","month");string x=service.State.Tasks.Last().Id;service.AddToList("Z","month");string z=service.State.Tasks.Last().Id;service.ReorderTask(z,x);service.MoveTask(c,"month");
                check(service.OrderedTasks("month",false).Select(t=>t.Text).SequenceEqual(new[]{"Z","X","C"}) && !service.State.Lists.Single(l=>l.Id=="today").TaskOrder.Contains(c),"moving into a manually arranged list appends and removes the old rank");
                rejected=false;try {service.ReorderTask(a,x);}catch(ArgumentException) {rejected=true;}check(rejected,"sorting rejects a destination from another list");
                frozen=Store.Encode(service.State);Directory.CreateDirectory(store.FilePath+".tmp");bool failed=false;
                try {service.ReorderTask(a,null);}catch(IOException) {failed=true;}catch(UnauthorizedAccessException) {failed=true;}
                check(failed && Store.Encode(service.State)==frozen && Store.Encode(new TaskService(store).State)==frozen,"failed order save preserves both memory and disk");Directory.Delete(store.FilePath+".tmp");
            }
        }
    }
    sealed partial class TodoForm
    {
        static void CanvasMouse(TaskCanvas canvas,string method,Point point,MouseButtons button=MouseButtons.Left)
        {typeof(TaskCanvas).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(canvas,new object[]{new MouseEventArgs(button,1,point.X,point.Y,0)});}
        static void NativeCanvasPointer(TaskCanvas canvas,int message,Point point,int buttons)
        {Native.SendMessage(canvas.Handle,message,new IntPtr(buttons),new IntPtr(unchecked(((point.Y&0xffff)<<16)|(point.X&0xffff))));}
        Point BodyPoint(TaskCanvas.Row row) {return new Point(row.TitleBounds.Left+D(8),row.TitleBounds.Top-list.ScrollOffset+D(8));}
        void RunReorderUiTests(Action<bool,string> check)
        {
            var bounds=Bounds;string original=CurrentListId;CloseDetail();Size=new Size(D(380),D(560));
            string board=service.CreateList("拖动排序检查");SwitchList(board);
            foreach(string text in new[]{"准备资料","联系检测机构","核对试验结果","整理会议记录"}) service.AddToList(text,board);RenderTasks();
            var ids=list.Items.Select(r=>r.Task.Id).ToArray();service.AddStep(ids[0],"整理样品清单");service.AddStep(ids[0],"核对资料");service.AddStep(ids[1],"确认检测安排");RenderTasks();
            var first=list.Items.First();Point start=BodyPoint(first);
            using(var normal=list.RenderScene(Color.Magenta))
            {
                CanvasMouse(list,"OnMouseDown",start);PumpFrames(480);
                using(var faded=list.RenderScene(Color.Lime))
                {
                    faded.Save(Path.Combine(uiTestDirectory,"drag-scene.png"));
                    var other=list.Items.Skip(1).First();var sample=new Point(other.Bounds.Left+other.Bounds.Width/2,other.Bottom-list.ScrollOffset-D(4));
                    check(faded.GetPixel(sample.X,sample.Y).GetBrightness()<normal.GetPixel(sample.X,sample.Y).GetBrightness()-.10F,"dragging fades other card surfaces into the widget background");
                    sample=new Point(first.Bounds.Width/2,first.Bottom-list.ScrollOffset-D(4));
                    check(Math.Abs(faded.GetPixel(sample.X,sample.Y).GetBrightness()-normal.GetPixel(sample.X,sample.Y).GetBrightness())<.02F,"floating task retains its full card opacity");
                    var toggle=first.StepsToggleBounds;toggle.Offset(0,-list.ScrollOffset);
                    using(var a=normal.Clone(toggle,System.Drawing.Imaging.PixelFormat.Format32bppArgb)) using(var b=faded.Clone(toggle,System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                        check(BitmapSignature(a)==BitmapSignature(b),"floating task preserves its complete step summary and icons");
                }
                SavePreview(Path.Combine(uiTestDirectory,"task-drag-highlight.png"));
            }
            check(list.IsReordering && !detailRoot.Visible && list.Cursor==Cursors.SizeAll,"holding a task body enters reorder mode without opening details");
            var last=list.Items.Last();Point destination=new Point(D(110),last.Bottom-list.ScrollOffset+D(2));CanvasMouse(list,"OnMouseMove",destination);
            SavePreview(Path.Combine(uiTestDirectory,"task-dragging.png"));CanvasMouse(list,"OnMouseUp",destination);Application.DoEvents();
            check(!list.IsReordering && !detailRoot.Visible && list.Items.Select(r=>r.Task.Id).SequenceEqual(new[]{ids[1],ids[2],ids[3],ids[0]}),"dropping a held task saves its new position without a detail click");
            check(new TaskService(store).OrderedTasks(board,false).Select(t=>t.Id).SequenceEqual(list.Items.Select(r=>r.Task.Id)),"dragged order is stored in the shared data");
            service.Undo();RenderTasks();check(list.Items.Select(r=>r.Task.Id).SequenceEqual(ids),"task undo restores the order before dragging");
            start=BodyPoint(list.Items.First());CanvasMouse(list,"OnMouseDown",start);PumpFrames(480);Native.SendMessage(list.Handle,0x100,new IntPtr((int)Keys.Escape),IntPtr.Zero);CanvasMouse(list,"OnMouseUp",start);
            check(!list.IsReordering && !detailRoot.Visible && list.Items.Select(r=>r.Task.Id).SequenceEqual(ids),"Escape cancels a held drag and suppresses the subsequent detail click");
            CanvasMouse(list,"OnMouseDown",start);CanvasMouse(list,"OnMouseUp",start);check(detailRoot.Visible && detailId==ids[0],"ordinary body clicks still open task details");CloseDetail();
            var circle=list.Items.First().CheckBounds;var point=new Point(circle.Left+D(12),circle.Top-list.ScrollOffset+D(12));CanvasMouse(list,"OnMouseDown",point);PumpFrames(480);
            check(!list.IsReordering,"completion circles never arm task dragging");CanvasMouse(list,"OnMouseUp",point);check(service.State.Tasks.Single(t=>t.Id==ids[0]).Done,"completion circles retain their independent action");service.Undo();RenderTasks();
            start=BodyPoint(list.Items.First());CanvasMouse(list,"OnMouseDown",start);CanvasMouse(list,"OnMouseMove",new Point(start.X+D(25),start.Y));PumpFrames(480);CanvasMouse(list,"OnMouseUp",start);
            check(!detailRoot.Visible && !list.IsReordering,"moving before the long-press threshold cancels the click instead of opening details");
            start=BodyPoint(list.Items.First());NativeCanvasPointer(list,0x201,start,1);PumpFrames(480);
            last=list.Items.Last();destination=new Point(D(110),last.Bottom-list.ScrollOffset+D(2));NativeCanvasPointer(list,0x200,destination,1);NativeCanvasPointer(list,0x202,destination,0);
            check(!list.IsReordering && !detailRoot.Visible && service.OrderedTasks(board,false).Last().Id==ids[0],"native mouse down, move and up messages complete a held drag without a click");service.Undo();RenderTasks();
            service.Toggle(ids[2]);service.Toggle(ids[3]);service.Settings(s=>s.Lists.Single(l=>l.Id==board).CompletedExpanded=true);RenderTasks();
            var completed=list.Items.Where(r=>r.Task.Done).ToArray();string moved=completed[0].Task.Id;start=BodyPoint(completed[0]);CanvasMouse(list,"OnMouseDown",start);PumpFrames(480);destination=new Point(D(110),completed[1].Bottom-list.ScrollOffset+D(2));CanvasMouse(list,"OnMouseMove",destination);CanvasMouse(list,"OnMouseUp",destination);
            check(service.OrderedTasks(board,true).Last().Id==moved && service.State.Tasks.Count(t=>t.ListId==board && t.Done)==2,"completed tasks can reorder inside their own section without changing completion");service.Undo();service.Toggle(ids[2]);service.Toggle(ids[3]);RenderTasks();
            for(int i=0;i<18;i++) service.AddToList("后续任务 "+i,board);RenderTasks();list.ScrollBy(-100000);start=BodyPoint(list.Items.First());CanvasMouse(list,"OnMouseDown",start);PumpFrames(480);CanvasMouse(list,"OnMouseMove",new Point(D(110),list.Height-D(2)));PumpFrames(180);
            check(list.IsReordering && list.ScrollOffset>0,"dragging near the bottom scrolls a long task list automatically");CanvasMouse(list,"OnMouseUp",new Point(-D(20),list.Height/2));check(!list.IsReordering && service.State.Lists.Single(l=>l.Id==board).TaskOrder==null,"dropping outside the list cancels ordering");list.ScrollBy(-100000);
            using(var menu=(ModernMenu)TaskMenu(ids[0]))
            {
                menu.Show(list,new Point(D(40),D(45)));var move=menu.Items.OfType<ModernMenuItem>().Single(i=>i.Text=="移动到列表");move.ShowDropDown();Application.DoEvents();
                var submenu=(ModernMenu)move.DropDown;
                check(move.HasDropDownItems && submenu.Visible && submenu.Renderer is ModernMenuRenderer && !Application.OpenForms.OfType<ListPickerDialog>().Any(),"move-to-list uses an actual modern submenu without a modal picker");
                check(!submenu.Items.OfType<ModernMenuItem>().Single(i=>i.Text=="拖动排序检查").Enabled,"submenu marks and disables the current list");
                using(var image=new Bitmap(submenu.Width,submenu.Height)) {submenu.DrawToBitmap(image,submenu.ClientRectangle);image.Save(Path.Combine(uiTestDirectory,"move-list-submenu.png"));}
                SaveMenuPreview(menu,"task-submenu-parent.png");submenu.Items.OfType<ModernMenuItem>().Single(i=>i.Text==service.State.Lists.Single(l=>l.Id==original).Name).PerformClick();
                check(service.State.Tasks.Single(t=>t.Id==ids[0]).ListId==original && !detailRoot.Visible,"a submenu destination moves the task directly and leaves the main list visible");
            }
            service.Delete(ids[0]);service.Settings(s=>{s.Tasks.RemoveAll(t=>t.ListId==board);s.Lists.RemoveAll(l=>l.Id==board);s.SelectedListId=original;});SwitchList(original);Bounds=bounds;RenderTasks();
        }
    }
}
