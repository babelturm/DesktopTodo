using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace DesktopTodo
{
    class ScheduleActionButton : FlatButton
    {
        readonly bool alarm;
        public ScheduleActionButton(string text,string name,bool alarm):base(text,name) {this.alarm=alarm;}
        protected override void DrawButtonContent(Graphics g)
        {
            float s=g.DpiX/96F;var state=g.Save();g.TranslateTransform(10*s,Height/2F-11*s);g.ScaleTransform(s,s);g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var pen=new Pen(ForeColor,1.4F){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})
            {
                if(alarm)
                {
                    g.DrawEllipse(pen,3,4,16,16);g.DrawLine(pen,11,7.5F,11,12);g.DrawLine(pen,11,12,14.5F,14);
                    // Bell supports and feet meet the clock outline, so none of
                    // the strokes appears to float beside the clock body.
                    g.DrawLine(pen,1.5F,5,5,1.5F);g.DrawLine(pen,3.5F,3,6,6);
                    g.DrawLine(pen,17,1.5F,20.5F,5);g.DrawLine(pen,18.5F,3,16,6);
                    g.DrawLine(pen,6,18.2F,4,21);g.DrawLine(pen,16,18.2F,18,21);
                }
                else
                {g.DrawRectangle(pen,2,4,18,17);g.DrawLine(pen,2,9,20,9);g.DrawLine(pen,6,1,6,6);g.DrawLine(pen,16,1,16,6);using(var brush=new SolidBrush(ForeColor)) for(int y=12;y<=17;y+=5) for(int x=6;x<=16;x+=5) g.FillRectangle(brush,x,y,1.8F,1.8F);}
            }
            g.Restore(state);
            TextRenderer.DrawText(g,Text,Font,new Rectangle((int)(42*s),0,Math.Max(1,Width-(int)(50*s)),Height),ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
    }
    // The complete calendar is painted controls; no native MonthCalendar popup.
    class ModernCalendarPanel : Panel
    {
        readonly float scale;readonly bool includeTime;
        readonly List<Font> fonts=new List<Font>();
        readonly Label heading=new Label(),error=new Label();
        public readonly DialogButton Previous=new DialogButton("‹",DialogButtonKind.Quiet),Next=new DialogButton("›",DialogButtonKind.Quiet);
        public readonly DialogButton SaveButton=new DialogButton("保存",DialogButtonKind.Primary),CancelAction=new DialogButton("取消");
        public readonly List<DialogButton> Days=new List<DialogButton>();
        public readonly DialogTextField Hour,Minute;
        public DateTime Value {get;private set;}
        public DateTime DisplayMonth {get;private set;}
        public TimeSpan Time {get;private set;}
        public event EventHandler Committed,Cancelled;
        int D(int n) {return (int)Math.Round(n*scale);}
        Font F(float n) {var f=new Font("Microsoft YaHei UI",n);fonts.Add(f);return f;}
        public ModernCalendarPanel(float scale,DateTime date,bool includeTime,TimeSpan time)
        {
            this.scale=scale;this.includeTime=includeTime;Value=date.Date;Time=time;
            BackColor=Color.White;Size=new Size(D(300),D(includeTime ? 408 : 354));Font=F(11);
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);
            heading.Font=F(14);heading.ForeColor=Color.FromArgb(115,115,115);heading.TextAlign=ContentAlignment.MiddleLeft;heading.SetBounds(D(12),D(8),D(204),D(38));Controls.Add(heading);
            Previous.Font=Next.Font=F(18);Previous.AccessibleName="上个月";Next.AccessibleName="下个月";
            Previous.SetBounds(D(216),D(8),D(32),D(36));Next.SetBounds(D(254),D(8),D(32),D(36));Controls.AddRange(new Control[]{Previous,Next});
            Previous.Click+=delegate {ShiftMonth(-1);};Next.Click+=delegate {ShiftMonth(1);};
            string[] weeks={"一","二","三","四","五","六","日"};
            for(int c=0;c<7;c++) {var label=new Label{Text=weeks[c],Font=F(10),TextAlign=ContentAlignment.MiddleCenter};label.SetBounds(D(10+c*40),D(49),D(40),D(28));Controls.Add(label);}
            for(int i=0;i<42;i++)
            {
                var day=new DialogButton("",DialogButtonKind.Quiet){Font=Font};day.SetBounds(D(12+(i%7)*40),D(80+(i/7)*34),D(36),D(32));
                day.Click+=delegate {if(day.Tag is DateTime) SelectDate((DateTime)day.Tag);};
                day.KeyDown+=delegate(object sender,KeyEventArgs e)
                {int delta=e.KeyCode==Keys.Left ? -1 : e.KeyCode==Keys.Right ? 1 : e.KeyCode==Keys.Up ? -7 : e.KeyCode==Keys.Down ? 7 : 0;if(delta!=0 && day.Tag is DateTime) {var d=(DateTime)day.Tag;if(d.Ticks+(long)delta*TimeSpan.TicksPerDay>=DateTime.MinValue.Ticks && d.Ticks+(long)delta*TimeSpan.TicksPerDay<=DateTime.MaxValue.Ticks) {SelectDate(d.AddDays(delta));FocusSelected();}e.SuppressKeyPress=true;}};
                Days.Add(day);Controls.Add(day);
            }
            Hour=new DialogTextField(scale,new WheelTimeInput(24));Minute=new DialogTextField(scale,new WheelTimeInput(60));Hour.Editor.AccessibleName="提醒小时";Minute.Editor.AccessibleName="提醒分钟";
            Hour.Editor.MaxLength=Minute.Editor.MaxLength=2;Hour.Editor.Text=time.Hours.ToString("00");Minute.Editor.Text=time.Minutes.ToString("00");
            Hour.SetBounds(D(12),D(292),D(128),D(36));Minute.SetBounds(D(160),D(292),D(128),D(36));Hour.Visible=Minute.Visible=includeTime;Controls.AddRange(new Control[]{Hour,Minute});
            if(includeTime) {var colon=new Label{Text=":",Font=Font,TextAlign=ContentAlignment.MiddleCenter};colon.SetBounds(D(140),D(292),D(20),D(36));Controls.Add(colon);}
            int footer=includeTime ? 360 : 306;error.ForeColor=Color.Firebrick;error.Font=F(8);error.SetBounds(D(12),D(331),D(276),D(22));error.Visible=includeTime;Controls.Add(error);
            Hour.Editor.TextChanged+=delegate {error.Text="";};Minute.Editor.TextChanged+=delegate {error.Text="";};
            KeyEventHandler timeKeys=delegate(object sender,KeyEventArgs e) {if(e.KeyCode==Keys.Enter) {e.SuppressKeyPress=true;SaveButton.PerformClick();}else if(e.KeyCode==Keys.Escape) {e.SuppressKeyPress=true;CancelAction.PerformClick();}};
            Hour.Editor.KeyDown+=timeKeys;Minute.Editor.KeyDown+=timeKeys;
            SaveButton.Font=CancelAction.Font=F(10);CancelAction.SetBounds(D(12),D(footer),D(134),D(34));SaveButton.SetBounds(D(154),D(footer),D(134),D(34));Controls.AddRange(new Control[]{CancelAction,SaveButton});
            CancelAction.Click+=delegate {if(Cancelled!=null) Cancelled(this,EventArgs.Empty);};
            SaveButton.Click+=delegate
            {int h=0,m=0;if(includeTime && (!int.TryParse(Hour.Editor.Text,out h)||h<0||h>23||!int.TryParse(Minute.Editor.Text,out m)||m<0||m>59)) {error.Text="请输入 0–23 时、0–59 分";return;}Time=new TimeSpan(h,m,0);if(Committed!=null) Committed(this,EventArgs.Empty);};
            error.TextChanged+=delegate {ArrangeFooter();};ArrangeFooter();SelectDate(date);
        }
        void ArrangeFooter()
        {
            bool showError=includeTime && error.Text.Length>0;error.Visible=showError;
            int footer=includeTime ? (showError ? 360 : 340) : 306;
            SaveButton.Top=CancelAction.Top=D(footer);Height=D(footer+48);
        }
        public void SelectDate(DateTime date) {Value=date.Date;DisplayMonth=new DateTime(date.Year,date.Month,1);RefreshDays();}
        public void ShiftMonth(int delta)
        {int index=(DisplayMonth.Year-1)*12+DisplayMonth.Month-1+delta;if(index<0||index>=9999*12) return;DisplayMonth=DisplayMonth.AddMonths(delta);RefreshDays();}
        public void FocusSelected() {foreach(var day in Days) if(day.Tag is DateTime && (DateTime)day.Tag==Value) {day.Focus();break;}}
        void RefreshDays()
        {
            heading.Text=DisplayMonth.ToString("yyyy年M月",CultureInfo.InvariantCulture);int start=((int)DisplayMonth.DayOfWeek+6)%7;
            Previous.Enabled=DisplayMonth.Year>1||DisplayMonth.Month>1;Next.Enabled=DisplayMonth.Year<9999||DisplayMonth.Month<12;
            for(int i=0;i<42;i++)
            {
                long ticks=DisplayMonth.Ticks+(long)(i-start)*TimeSpan.TicksPerDay;var button=Days[i];
                button.Enabled=ticks>=DateTime.MinValue.Ticks && ticks<=DateTime.MaxValue.Ticks;
                if(!button.Enabled) {button.Tag=null;button.Text="";continue;}
                var date=new DateTime(ticks);button.Tag=date;button.Text=date.Day.ToString();button.Kind=date==Value ? DialogButtonKind.Primary : DialogButtonKind.Quiet;
                button.ForeColor=date.Month==DisplayMonth.Month ? Color.FromArgb(32,32,32) : Color.FromArgb(145,145,145);
                button.AccessibleName=date.ToString("yyyy年M月d日 dddd",CultureInfo.GetCultureInfo("zh-CN"));button.Invalidate();
            }
        }
        protected override void Dispose(bool disposing) {base.Dispose(disposing);if(disposing) foreach(var font in fonts) font.Dispose();}
    }
}
