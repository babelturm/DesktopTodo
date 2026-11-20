using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace DesktopTodo
{
    // A zero modulus denotes the combined HH:mm editor. Wheel changes stay
    // local to the selected component and never change the reminder date.
    sealed class WheelTimeInput : TextBox
    {
        readonly int modulus;int remainder;
        public WheelTimeInput(int modulus=0)
        {this.modulus=modulus;TextAlign=HorizontalAlignment.Center;AccessibleDescription="滚轮向上增加，向下减少；支持直接输入和上下方向键";}
        void Step(int ticks,bool hours)
        {
            int value=0;DateTime parsed;
            int hour=0,minute=0;
            if(modulus==0)
            {if(DateTime.TryParseExact(Text,new[]{"H:mm","HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed)) {hour=parsed.Hour;minute=parsed.Minute;}value=hours ? hour : minute;}
            else int.TryParse(Text,out value);
            int limit=modulus==0 ? (hours ? 24 : 60) : modulus;
            value=((value%limit+ticks)%limit+limit)%limit;
            int start=SelectionStart,length=SelectionLength;
            if(modulus==0) {if(hours) hour=value;else minute=value;Text=hour.ToString("00")+":"+minute.ToString("00");}
            else Text=value.ToString("00");
            SelectionStart=Math.Min(start,TextLength);SelectionLength=Math.Min(length,TextLength-SelectionStart);
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x20A)
            {
                remainder+=unchecked((short)((m.WParam.ToInt64()>>16)&0xffff));int ticks=remainder/120;remainder%=120;
                if(ticks!=0)
                {
                    long p=m.LParam.ToInt64();var point=PointToClient(new Point(unchecked((short)(p&0xffff)),unchecked((short)((p>>16)&0xffff))));
                    Step(ticks,point.X<Width/2);
                }
                m.Result=IntPtr.Zero;return;
            }
            base.WndProc(ref m);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(e.KeyCode==Keys.Up || e.KeyCode==Keys.Down) {remainder=0;Step(e.KeyCode==Keys.Up ? 1 : -1,SelectionStart<3);e.SuppressKeyPress=true;}
            base.OnKeyDown(e);
        }
        protected override bool IsInputKey(Keys keyData)
        {var key=keyData&Keys.KeyCode;return key==Keys.Up || key==Keys.Down || base.IsInputKey(keyData);}
    }
}
