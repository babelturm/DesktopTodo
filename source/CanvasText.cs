using System.Drawing;
using System.Windows.Forms;

namespace DesktopTodo
{
    static class CanvasText
    {
        // A memory DC can report a different DPI from its bitmap. Use GDI+
        // for cached drag cards so their text keeps the widget's physical size.
        public static void Draw(Graphics g,string text,Font font,Rectangle bounds,Color color,TextFormatFlags flags,bool bitmap)
        {
            if(!bitmap) {TextRenderer.DrawText(g,text,font,bounds,color,flags);return;}
            using(var format=new StringFormat()) using(var brush=new SolidBrush(color))
            {
                format.Alignment=(flags&TextFormatFlags.HorizontalCenter)!=0 ? StringAlignment.Center : StringAlignment.Near;
                format.LineAlignment=(flags&TextFormatFlags.VerticalCenter)!=0 ? StringAlignment.Center : StringAlignment.Near;
                if((flags&TextFormatFlags.SingleLine)!=0) format.FormatFlags|=StringFormatFlags.NoWrap;
                format.Trimming=(flags&TextFormatFlags.EndEllipsis)!=0 ? StringTrimming.EllipsisCharacter : StringTrimming.None;
                g.DrawString(text,font,brush,bounds,format);
            }
        }
    }
}
