using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace DesktopTodo
{
    class TaskReorderEventArgs : EventArgs
    {public readonly string Id,BeforeId;public TaskReorderEventArgs(string id,string beforeId) {Id=id;BeforeId=beforeId;}}
    partial class TaskCanvas
    {
        readonly Timer holdTimer=new Timer{Interval=450},edgeTimer=new Timer{Interval=30};
        string draggingTask,beforeTask;Point pressPoint;int ghostGrab,insertionY;bool leftHeld,suppressRelease;
        Bitmap dragBackground,dragCard;
        public bool IsReordering {get{return draggingTask!=null;}}
        public event EventHandler<TaskReorderEventArgs> ReorderRequested;
        void InitializeReordering()
        {
            holdTimer.Tick+=delegate
            {
                holdTimer.Stop();var row=rows.FirstOrDefault(r=>r.Task.Id==pressedId);
                if(!leftHeld || row==null || !Enabled || !Visible || !Capture) return;
                PrepareDragImages(row);draggingTask=row.Task.Id;suppressRelease=true;ghostGrab=Math.Min(D(35),Math.Max(0,pressPoint.Y-View(row.Bounds).Top));
                wheel.Stop();UpdateInsertion();edgeTimer.Start();RefreshPointerCursor();Invalidate();
            };
            edgeTimer.Tick+=delegate
            {
                if(!IsReordering) {edgeTimer.Stop();return;}
                if(pointerLocation.X<0 || pointerLocation.X>CardWidth) return;
                int amount=pointerLocation.Y<D(28) ? -D(10) : pointerLocation.Y>Height-D(28) ? D(10) : 0;
                if(amount==0) return;int next=Math.Max(0,Math.Min(MaxOffset,offset+amount));
                if(next!=offset) {offset=next;UpdateInsertion();Invalidate();}
            };
            Disposed+=delegate {holdTimer.Dispose();edgeTimer.Dispose();DisposeDragImages();};
        }
        void ArmReordering(Row row,MouseEventArgs e)
        {
            if(row==null || e.Button!=MouseButtons.Left || pressedPart!=TaskPart.Body) return;
            leftHeld=true;pressPoint=e.Location;Capture=true;holdTimer.Start();
        }
        bool HandleReorderMove(MouseEventArgs e)
        {
            if(IsReordering) {UpdateInsertion();Invalidate();return true;}
            if(holdTimer.Enabled && (Math.Abs(e.X-pressPoint.X)>SystemInformation.DragSize.Width/2 || Math.Abs(e.Y-pressPoint.Y)>SystemInformation.DragSize.Height/2))
            {holdTimer.Stop();leftHeld=false;suppressRelease=true;}
            return false;
        }
        void UpdateInsertion()
        {
            var dragged=rows.FirstOrDefault(r=>r.Task.Id==draggingTask);if(dragged==null) return;
            var group=rows.Where(r=>r.Task.Done==dragged.Task.Done && r.Task.Id!=draggingTask).ToList();
            var before=group.FirstOrDefault(r=>pointerLocation.Y+offset<r.Bounds.Top+r.Height/2);
            beforeTask=before==null ? null : before.Task.Id;
            insertionY=before!=null ? before.Bounds.Top-D(1) : group.Count>0 ? group.Last().Bottom+D(1) : dragged.Bounds.Top;
        }
        bool CompleteReorderPointer(MouseEventArgs e)
        {
            bool armed=holdTimer.Enabled || leftHeld;holdTimer.Stop();leftHeld=false;
            if(IsReordering)
            {
                UpdateInsertion();string id=draggingTask,before=beforeTask;bool commit=e.Button==MouseButtons.Left && ClientRectangle.Contains(e.Location) && e.X<CardWidth;
                CancelReordering(true);pressedId=null;
                if(commit && ReorderRequested!=null) ReorderRequested(this,new TaskReorderEventArgs(id,before));return true;
            }
            if(armed && Capture) Capture=false;return suppressRelease;
        }
        void CancelReordering(bool suppress)
        {
            if(holdTimer==null) return;
            bool active=IsReordering || holdTimer.Enabled;
            holdTimer.Stop();edgeTimer.Stop();draggingTask=beforeTask=null;leftHeld=false;
            DisposeDragImages();
            if(active && suppress) suppressRelease=true;else if(!suppress) suppressRelease=false;
            if(active && Capture) Capture=false;
            if(active) {RefreshPointerCursor();Invalidate();}
        }
        void PaintReordering(Graphics g)
        {
            if(!IsReordering) return;var row=rows.FirstOrDefault(r=>r.Task.Id==draggingTask);if(row==null) return;
            if(dragBackground==null || dragBackground.Size!=ClientSize) PrepareDragImages(row);
            // Blend the actual widget background over the complete card. Both
            // the surface and its contents fade together, unlike a white veil.
            using(var fade=new ImageAttributes())
            {
                var matrix=new ColorMatrix();matrix.Matrix33=.50F;fade.SetColorMatrix(matrix);
                foreach(var other in rows)
                {
                    var rect=View(other.Bounds);if(rect.Bottom<0 || rect.Top>Height) continue;
                    if(other.Task.Id==draggingTask) {RestoreDragBackground(g,rect,null);continue;}
                    RestoreDragBackground(g,rect,fade);
                }
                if(!completedBounds.IsEmpty) RestoreDragBackground(g,View(completedBounds),fade);
            }
            int y=Math.Max(D(2),Math.Min(Height-D(2),insertionY-offset));
            int h=dragCard.Height,top=pointerLocation.Y-ghostGrab;
            var ghost=new Rectangle(0,top,CardWidth,h);
            if(y<ghost.Top || y>ghost.Bottom) using(var pen=new Pen(colors.Accent,Math.Max(2,D(2)))) g.DrawLine(pen,D(6),y,CardWidth-D(6),y);
            using(var shadow=new SolidBrush(Color.FromArgb(24,20,30,70)))
            using(var path=Shapes.Round(new RectangleF(ghost.X+D(1),ghost.Y+D(2),ghost.Width-D(1),ghost.Height-D(1)),D(7))) g.FillPath(shadow,path);
            using(var fill=new SolidBrush(colors.Row)) using(var path=Shapes.Round(new RectangleF(ghost.X,ghost.Y,ghost.Width-1,ghost.Height-1),D(7))) g.FillPath(fill,path);
            var clip=g.Save();g.SetClip(Rectangle.Inflate(ghost,-D(2),-D(2)),CombineMode.Intersect);
            g.DrawImage(dragCard,ghost,0,0,dragCard.Width,dragCard.Height,GraphicsUnit.Pixel);g.Restore(clip);
        }
        void PrepareDragImages(Row row)
        {
            DisposeDragImages();
            dragBackground=new Bitmap(Math.Max(1,Width),Math.Max(1,Height),PixelFormat.Format32bppRgb);
            // GDI text rendering does not preserve alpha on ARGB bitmaps. Keep
            // the cached card opaque and draw its rounded edge separately.
            dragCard=new Bitmap(Math.Max(1,CardWidth),Math.Max(1,Math.Min(row.Height,D(160))),PixelFormat.Format32bppRgb);
            using(var screen=CreateGraphics()) {dragBackground.SetResolution(screen.DpiX,screen.DpiY);dragCard.SetResolution(screen.DpiX,screen.DpiY);}
            using(var background=Graphics.FromImage(dragBackground)) OnPaintBackground(new PaintEventArgs(background,ClientRectangle));
            using(var card=Graphics.FromImage(dragCard)) {card.Clear(colors.Row);card.SmoothingMode=SmoothingMode.AntiAlias;card.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;PaintTaskRow(card,row,rect=>{rect.Offset(-row.Bounds.X,-row.Bounds.Y);return rect;},true);}
        }
        void RestoreDragBackground(Graphics g,Rectangle bounds,ImageAttributes attributes)
        {
            var rect=Rectangle.Intersect(bounds,ClientRectangle);if(rect.IsEmpty) return;
            g.DrawImage(dragBackground,rect,rect.X,rect.Y,rect.Width,rect.Height,GraphicsUnit.Pixel,attributes);
        }
        void DisposeDragImages()
        {
            if(dragBackground!=null) {dragBackground.Dispose();dragBackground=null;}
            if(dragCard!=null) {dragCard.Dispose();dragCard=null;}
        }
    }
}
