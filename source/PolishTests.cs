using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace DesktopTodo
{
    sealed partial class TodoForm
    {
        static void PumpFrames(int milliseconds)
        {var clock=Stopwatch.StartNew();while(clock.ElapsedMilliseconds<milliseconds) {Application.DoEvents();Thread.Sleep(4);}}
        static void SendTimeWheel(TextBox editor,int delta,bool right=false)
        {
            var p=editor.PointToScreen(new Point(right ? editor.Width*3/4 : editor.Width/4,editor.Height/2));
            int packed=unchecked(((p.Y&0xffff)<<16)|(p.X&0xffff));
            Native.SendMessage(editor.Handle,0x20A,new IntPtr(unchecked(delta<<16)),new IntPtr(packed));
        }
        void RunPolishUiTests(Action<bool,string> check)
        {
            var bounds=Bounds;Size=new Size(D(380),D(560));
            service.Add("紧凑任务与日历检查");string id=service.State.Tasks.Last().Id;
            service.SetDueDate(id,new DateTime(2026,11,4));OpenDetail(id);
            var schedule=detailList.Items.Single(c=>c.Name=="schedule-detail");
            var actions=schedule.Controls.OfType<ScheduleActionButton>().ToArray();
            check(actions.Length==2 && actions.All(b=>b.Height==D(43) && b.Font.Size==10),"schedule rows gain 30 percent height and use smaller text with connected icons");
            check(actions.Single(b=>b.AccessibleName=="设置截止日期").Text=="11月4日，周三 到期","deadline action shows month, date, weekday and due suffix");
            check(detailRoot.Visible && detailTitleInput.Text=="紧凑任务与日历检查" && !header.Visible,"detail becomes visible with its complete content already built");
            var selector=detailList.Items.Single(c=>c.Name=="list-detail").Controls.OfType<DialogButton>().Single();
            detailTitleInput.Text="列表下拉中保留编辑";selector.PerformClick();
            check(detailListPopup!=null && detailListPopup.Visible && !Application.OpenForms.OfType<ListPickerDialog>().Any(),"detail list chevron opens an anchored dropdown instead of a dialog");
            detailListPopup.Items.OfType<ModernMenuItem>().Single(i=>i.Text==service.State.Lists.Single(l=>l.Id=="month").Name).PerformClick();
            check(detailRoot.Visible && service.State.Tasks.Single(t=>t.Id==id).ListId=="month" && detailTitleInput.Text=="列表下拉中保留编辑","dropdown moves the task while preserving the draft and detail page");
            Height=D(420);detailList.ScrollBy(100000);detailBack.Focus();var noteCard=detailList.Items.Single(c=>c.Name=="notes-detail");int start=noteCard.Top,detailPasses=detailList.LayoutPasses;
            SendNoteWheel((NoteInput)notesInput,120);int early=noteCard.Top;PumpFrames(50);int later=noteCard.Top;PumpFrames(220);
            check(early>start && later>early && detailList.LayoutPasses==detailPasses,"detail wheel progresses across frames without rebuilding cards or measuring text");
            Height=D(560);detailList.ScrollBy(100000);SavePreview(System.IO.Path.Combine(uiTestDirectory,"compact-details.png"));CloseDetail();
            using(var editor=new ScheduleDialog(true,null))
            {
                editor.Shown+=delegate
                {
                    editor.SelectAbsolute(DateTime.Today.AddDays(2).AddHours(9).AddMinutes(30));var field=DialogControls(editor).OfType<DialogDateField>().Single();DateTime original=field.Value;
                    field.PerformClick();var popup=field.ActivePopup;var calendar=(ModernCalendarPanel)popup.Items.OfType<ToolStripControlHost>().Single().Control;
                    check(calendar.Days.Count==42 && calendar.Hour.Visible && calendar.Minute.Visible && !DialogControls(calendar).Any(c=>c is MonthCalendar),"custom reminder calendar has six weeks and separate hour and minute fields");
                    check(calendar.CancelAction.Top-calendar.Hour.Bottom<=D(14),"calendar action buttons sit close to the time fields without a permanent error gap");
                    calendar.SelectDate(new DateTime(2028,2,29));calendar.Previous.PerformClick();calendar.Next.PerformClick();
                    check(calendar.DisplayMonth==new DateTime(2028,2,1) && calendar.Days.Any(d=>d.Tag is DateTime && (DateTime)d.Tag==new DateTime(2028,2,29)),"calendar navigation retains leap-day selection");
                    calendar.CancelAction.PerformClick();check(field.Value==original && field.ActivePopup==null,"cancel discards calendar day changes");
                    field.PerformClick();calendar=(ModernCalendarPanel)field.ActivePopup.Items.OfType<ToolStripControlHost>().Single().Control;
                    check(calendar.Hour.Editor.TextAlign==HorizontalAlignment.Center && calendar.Minute.Editor.TextAlign==HorizontalAlignment.Center,"hour and minute numbers are centered in their fields");
                    calendar.Hour.Editor.Text="23";bool hourFocused=calendar.Hour.Editor.Focused;SendTimeWheel(calendar.Hour.Editor,120);
                    check(calendar.Hour.Editor.Text=="00" && calendar.Hour.Editor.Focused==hourFocused,"hour wheel wraps from 23 to 00 without changing focus");
                    calendar.Minute.Editor.Text="00";SendTimeWheel(calendar.Minute.Editor,-120);
                    check(calendar.Minute.Editor.Text=="59" && field.Value==original,"minute wheel wraps independently without changing the selected date");
                    SendTimeWheel(calendar.Minute.Editor,60);check(calendar.Minute.Editor.Text=="59","partial time-wheel input waits for a complete step");
                    SendTimeWheel(calendar.Minute.Editor,60);check(calendar.Minute.Editor.Text=="00","partial time-wheel input accumulates to one minute");
                    calendar.Hour.Editor.Focus();calendar.Hour.Editor.SelectAll();SendTimeWheel(calendar.Hour.Editor,-120);
                    check(calendar.Hour.Editor.Text=="23" && calendar.Hour.Editor.Focused && calendar.Hour.Editor.SelectionLength==2,"time wheel preserves the focused editor and selection");
                    DateTime selected=DateTime.Today.AddDays(3);calendar.SelectDate(selected.AddDays(-1));calendar.Days.Single(d=>d.Tag is DateTime && (DateTime)d.Tag==selected).PerformClick();
                    check(calendar.Value==selected && field.Value==original && field.ActivePopup.Visible,"clicking a calendar day updates only the draft until save");
                    int compactHeight=calendar.Height;calendar.Hour.Editor.Text="25";calendar.SaveButton.PerformClick();
                    check(field.ActivePopup!=null && field.Value==original,"invalid calendar hour keeps the popup open without changing the reminder");
                    check(calendar.Height>compactHeight && calendar.CancelAction.Top-calendar.Hour.Bottom>=D(28),"invalid time reserves temporary space above the buttons for its error");
                    calendar.Hour.Editor.Text="14";calendar.Minute.Editor.Text="05";
                    check(calendar.Height==compactHeight,"correcting time removes temporary error space");
                    using(var image=new Bitmap(field.ActivePopup.Width,field.ActivePopup.Height)) {field.ActivePopup.DrawToBitmap(image,field.ActivePopup.ClientRectangle);image.Save(System.IO.Path.Combine(uiTestDirectory,"modern-reminder-calendar.png"));}
                    calendar.SaveButton.PerformClick();check(field.Value==selected && field.TimeValue==new TimeSpan(14,5,0) && field.ActivePopup==null,"calendar save commits day and minute together");
                    var timeEditor=DialogControls(editor).OfType<TextBox>().Single(t=>t.AccessibleName=="提醒时间");
                    SendTimeWheel(timeEditor,120);SendTimeWheel(timeEditor,120,true);
                    check(timeEditor.Text=="15:06" && timeEditor.TextAlign==HorizontalAlignment.Center,"combined time field centers numbers and wheels the component under the pointer");
                    SendTimeWheel(timeEditor,-120);SendTimeWheel(timeEditor,-120,true);
                    timeEditor.Focus();timeEditor.SelectionStart=3;timeEditor.SelectionLength=0;
                    Native.SendMessage(timeEditor.Handle,0x100,new IntPtr((int)Keys.Up),IntPtr.Zero);
                    check(timeEditor.Text=="14:06","up arrow adjusts the time component at the caret");
                    Native.SendMessage(timeEditor.Handle,0x100,new IntPtr((int)Keys.Down),IntPtr.Zero);
                    editor.ConfirmButton.PerformClick();
                };
                check(ShowUtilityDialog(editor)==DialogResult.OK && editor.Selected.Value.LocalDateTime.TimeOfDay==new TimeSpan(14,5,0),"reminder dialog confirms the custom calendar's selected time");
            }
            using(var editor=new ScheduleDialog(false,null))
            {
                editor.Shown+=delegate
                {
                    var field=DialogControls(editor).OfType<DialogDateField>().Single();field.PerformClick();var popup=field.ActivePopup;var calendar=(ModernCalendarPanel)popup.Items.OfType<ToolStripControlHost>().Single().Control;
                    check(!calendar.Hour.Visible && !calendar.Minute.Visible,"deadline calendar omits reminder time fields");
                    calendar.SelectDate(new DateTime(2026,11,4));
                    using(var image=new Bitmap(popup.Width,popup.Height)) {popup.DrawToBitmap(image,popup.ClientRectangle);image.Save(System.IO.Path.Combine(uiTestDirectory,"modern-deadline-calendar.png"));}
                    calendar.SaveButton.PerformClick();editor.ConfirmButton.PerformClick();
                };ShowUtilityDialog(editor);
                check(editor.Selected.Value.LocalDateTime.Date==new DateTime(2026,11,4),"deadline calendar commits the selected day");
            }
            SwitchList("month");for(int i=0;i<30;i++) service.AddToList("平滑滚动检查 "+i,"month");RenderTasks();list.ScrollBy(-100000);
            var rows=list.Items.Where(r=>r.Task.Text.StartsWith("平滑滚动检查 ")).ToArray();check(rows[0].Height==D(46) && rows[1].Bounds.Top-rows[0].Bottom==D(2),"plain task cards are 20 percent shorter with half-size gaps");
            int passes=list.LayoutPasses;Native.SendMessage(list.Handle,0x20A,new IntPtr(unchecked(-120<<16)),IntPtr.Zero);int first=list.ScrollOffset;
            PumpFrames(55);int middle=list.ScrollOffset;PumpFrames(240);int final=list.ScrollOffset;
            check(first>0 && first<middle && middle<=final && final==D(56),"wheel scrolling progresses across frames to its exact target");
            check(list.LayoutPasses==passes,"smooth scrolling never measures or rebuilds task layout during frames");
            Native.SendMessage(list.Handle,0x20A,new IntPtr(unchecked(-120<<16)),IntPtr.Zero);list.ScrollBy(-100000);PumpFrames(100);check(list.ScrollOffset==0,"direct scroll cancels pending wheel movement");
            service.Settings(s=>s.Tasks.RemoveAll(t=>t.Text.StartsWith("平滑滚动检查 ")));RenderTasks();service.Delete(id);Bounds=bounds;RenderTasks();
        }
    }
}
