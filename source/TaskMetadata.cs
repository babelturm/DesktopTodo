using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace DesktopTodo
{
    enum TaskMetaGlyph { None, Calendar, Bell, Note }
    sealed class TaskMetaItem
    {
        public readonly TaskMetaGlyph Glyph; public readonly string Text;
        public TaskMetaItem(TaskMetaGlyph glyph,string text) {Glyph=glyph;Text=text;}
    }
    static class TaskMetadataPresentation
    {
        static readonly string[] Weekdays={"周日","周一","周二","周三","周四","周五","周六"};
        public static string ReminderText(DateTimeOffset when,DateTimeOffset now,TimeZoneInfo zone)
        {
            var target=TimeZoneInfo.ConvertTime(when,zone);var today=TimeZoneInfo.ConvertTime(now,zone);
            if(target.Date==today.Date) return target.ToString("HH:mm",CultureInfo.InvariantCulture);
            return target.ToString(target.Year==today.Year ? "M月d日" : "yyyy年M月d日",CultureInfo.InvariantCulture)+"，"+Weekdays[(int)target.DayOfWeek];
        }
        public static List<TaskMetaItem> Build(Todo task,DateTimeOffset now)
        {
            var items=new List<TaskMetaItem>();
            if(task.ReminderUtc!=null) items.Add(new TaskMetaItem(TaskMetaGlyph.Bell,ReminderText(DateTimeOffset.Parse(task.ReminderUtc),now,TimeZoneInfo.Local)+(task.ReminderDeliveredUtc==null ? "" : "（已提醒）")));
            if(task.DueDate!=null) items.Add(new TaskMetaItem(TaskMetaGlyph.Calendar,"截止 "+DateTime.ParseExact(task.DueDate,"yyyy-MM-dd",CultureInfo.InvariantCulture).ToString("M月d日")));
            if(!string.IsNullOrWhiteSpace(task.Notes)) items.Add(new TaskMetaItem(TaskMetaGlyph.Note,"有备注"));
            return items;
        }
    }
    sealed class TaskMetaLayout
    {
        public sealed class Item {public TaskMetaItem Value;public Rectangle Bounds;public bool Separator;}
        public readonly List<Item> Items=new List<Item>();
        public int Height;
        public static TaskMetaLayout Create(IEnumerable<TaskMetaItem> values,Font font,int width,float scale)
        {
            Func<int,int> d=n=>(int)Math.Round(n*scale);var layout=new TaskMetaLayout();int x=0,y=0,line=d(20);
            foreach(var value in values)
            {
                int size=Math.Min(width,TextRenderer.MeasureText(value.Text,font,Size.Empty,TextFormatFlags.NoPadding).Width+(value.Glyph==TaskMetaGlyph.None ? 0 : d(17)));
                int separator=x>0 ? d(14) : 0;
                if(x>0 && x+separator+size>width) {x=0;y+=line;separator=0;}
                layout.Items.Add(new Item{Value=value,Bounds=new Rectangle(x,y,Math.Max(1,size+separator),line),Separator=separator>0});x+=size+separator;
            }
            layout.Height=layout.Items.Count==0 ? 0 : y+line;return layout;
        }
        public void Draw(Graphics g,Point origin,Font font,Color color,float scale,bool bitmap=false)
        {
            Func<int,int> d=n=>(int)Math.Round(n*scale);
            foreach(var item in Items)
            {
                var bounds=item.Bounds;bounds.Offset(origin);int left=bounds.Left;
                if(item.Separator) {using(var brush=new SolidBrush(color)) g.FillEllipse(brush,left+d(5),bounds.Top+bounds.Height/2-d(1),d(2),d(2));left+=d(14);}
                if(item.Value.Glyph!=TaskMetaGlyph.None) {DrawGlyph(g,new Rectangle(left,bounds.Top+(bounds.Height-d(14))/2,d(12),d(14)),item.Value.Glyph,color);left+=d(17);}
                CanvasText.Draw(g,item.Value.Text,font,new Rectangle(left,bounds.Top,Math.Max(1,bounds.Right-left),bounds.Height),color,TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix,bitmap);
            }
        }
        static void DrawGlyph(Graphics g,Rectangle bounds,TaskMetaGlyph glyph,Color color)
        {
            var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(bounds.X,bounds.Y);g.ScaleTransform(bounds.Width/14F,bounds.Height/16F);
            using(var pen=new Pen(color,1.05F){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})
            {
                if(glyph==TaskMetaGlyph.Note)
                {g.DrawPolygon(pen,new[]{new PointF(2,1.5F),new PointF(9,1.5F),new PointF(13,5.5F),new PointF(13,14.5F),new PointF(2,14.5F)});g.DrawLines(pen,new[]{new PointF(9,1.5F),new PointF(9,5.5F),new PointF(13,5.5F)});}
                else if(glyph==TaskMetaGlyph.Bell)
                {g.DrawArc(pen,3,3,8,8,180,180);g.DrawLines(pen,new[]{new PointF(3,7),new PointF(3,10.5F),new PointF(1.8F,12),new PointF(12.2F,12),new PointF(11,10.5F),new PointF(11,7)});g.DrawArc(pen,5,11,4,3,0,180);g.DrawLine(pen,7,1.5F,7,3);}
                else if(glyph==TaskMetaGlyph.Calendar)
                {g.DrawRectangle(pen,2,3,10,11);g.DrawLine(pen,2,6,12,6);g.DrawLine(pen,5,1,5,4);g.DrawLine(pen,9,1,9,4);}
            }
            g.Restore(state);
        }
    }
}
