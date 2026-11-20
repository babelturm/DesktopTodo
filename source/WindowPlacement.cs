using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DesktopTodo
{
    static class WindowPlacement
    {
        public static bool Find(Rectangle requested,IEnumerable<Rectangle> workingAreas,IEnumerable<Rectangle> occupied,int gap,out Rectangle result)
        {
            var blockers=occupied.ToList(); Rectangle best=Rectangle.Empty; double bestScore=double.MaxValue;
            foreach(var area in workingAreas)
            {
                if(requested.Width>area.Width || requested.Height>area.Height || requested.Width<1 || requested.Height<1) continue;
                var xs=new HashSet<int>{area.Left,area.Right-requested.Width,Math.Max(area.Left,Math.Min(area.Right-requested.Width,requested.X))};
                var ys=new HashSet<int>{area.Top,area.Bottom-requested.Height,Math.Max(area.Top,Math.Min(area.Bottom-requested.Height,requested.Y))};
                foreach(var b in blockers) {xs.Add(b.Right+gap);xs.Add(b.Left-gap-requested.Width);ys.Add(b.Bottom+gap);ys.Add(b.Top-gap-requested.Height);}
                foreach(int x in xs) foreach(int y in ys)
                {
                    var candidate=new Rectangle(x,y,requested.Width,requested.Height);
                    if(!area.Contains(candidate) || blockers.Any(b=>Rectangle.Inflate(b,gap,gap).IntersectsWith(candidate))) continue;
                    double dx=(double)x-requested.X,dy=(double)y-requested.Y,score=dx*dx+dy*dy;
                    if(score<bestScore) {best=candidate;bestScore=score;}
                }
            }
            result=best; return !best.IsEmpty;
        }
        public static bool FindSized(Rectangle requested,Size minimum,IEnumerable<Rectangle> areas,IEnumerable<Rectangle> occupied,int gap,out Rectangle result)
        {
            var available=areas.ToList();var blockers=occupied.ToList();
            foreach(var size in new[]{requested.Size,new Size(requested.Width,minimum.Height),new Size(minimum.Width,requested.Height),minimum}.Distinct())
                if(Find(new Rectangle(requested.Location,size),available,blockers,gap,out result)) return true;
            result=Rectangle.Empty;return false;
        }
    }
}
