using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DesktopTodo
{
    sealed partial class TodoForm
    {
        static void SendNoteWheel(NoteInput editor,int delta)
        { Native.SendMessage(editor.Handle,0x20A,new IntPtr(unchecked(delta<<16)),IntPtr.Zero); }
        static int FirstNoteLine(NoteInput editor)
        { return Native.SendMessage(editor.Handle,0xCE,IntPtr.Zero,IntPtr.Zero).ToInt32(); }
        void RunNoteWheelUiTests(Action<bool,string> check)
        {
            Rectangle original=Bounds;SetBounds(Left,Top,Width,D(420));
            service.Add("备注滚轮检查");string id=service.State.Tasks.Last().Id;OpenDetail(id);
            var editor=(NoteInput)notesInput;var card=detailList.Items.Single(c=>c.Name=="notes-detail");
            detailList.ScrollBy(100000);detailBack.Focus();int top=card.Top;
            SendNoteWheel(editor,120);
            check(detailList.HasOverflow && card.Top>top && !editor.Focused,"wheel over an unfocused empty note scrolls the detail page without stealing focus");
            editor.Text="短备注，保留输入位置";editor.Focus();editor.Select(2,3);detailList.ScrollBy(100000);top=card.Top;
            SendNoteWheel(editor,120);
            check(card.Top>top && editor.Focused && editor.SelectionStart==2 && editor.SelectionLength==3,"wheel over a focused short note scrolls details and preserves the caret and selection");
            detailList.ScrollBy(-100000);top=card.Top;SendNoteWheel(editor,-120);
            check(card.Top<top,"downward wheel over short notes also scrolls the detail page");
            detailList.ScrollBy(100000);top=card.Top;SendNoteWheel(editor,60);
            check(card.Top==top,"a partial wheel delta is retained without an oversized jump");
            SendNoteWheel(editor,60);check(card.Top>top,"high-resolution wheel deltas accumulate into detail scrolling");
            string content=string.Join("\r\n",Enumerable.Range(1,180).Select(i=>"第 "+i+" 行：长备注滚动检查"));
            editor.Text=content;detailList.LayoutItems();check(editor.Focus(),"long-note wheel test starts with the native editor focused");editor.Select(0,0);
            Native.SendMessage(editor.Handle,0xB6,IntPtr.Zero,new IntPtr(-100000));detailList.ScrollBy(-100000);
            top=card.Top;int line=FirstNoteLine(editor);SendNoteWheel(editor,-120);
            check(editor.ScrollBars==ScrollBars.Vertical && FirstNoteLine(editor)>line && card.Top==top,"long notes scroll their own text before moving the detail page");
            Native.SendMessage(editor.Handle,0xB6,IntPtr.Zero,new IntPtr(100000));top=card.Top;line=FirstNoteLine(editor);SendNoteWheel(editor,-120);
            check(card.Top<top && FirstNoteLine(editor)==line,"wheel continues into the detail page at the bottom of long notes");
            detailList.ScrollBy(100000);Native.SendMessage(editor.Handle,0xB6,IntPtr.Zero,new IntPtr(-100000));top=card.Top;SendNoteWheel(editor,120);
            check(card.Top>top && FirstNoteLine(editor)==0,"wheel continues into the detail page at the top of long notes");
            check(editor.Text==content && editor.Focused && editor.SelectionStart==0,"nested wheel scrolling leaves note content and focus intact (text="+(editor.Text==content)+", focus="+editor.Focused+", caret="+editor.SelectionStart+")");
            check(SaveDetailDraft(false) && service.State.Tasks.Single(t=>t.Id==id).Notes==content,"notes still save correctly after nested scrolling");
            CloseDetail();Bounds=original;service.Delete(id);RenderTasks();
        }
    }
}
