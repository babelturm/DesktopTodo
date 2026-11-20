using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace DesktopTodo
{
    // Animate offsets only. Text measurement and task layout stay outside ticks.
    sealed class SmoothWheel : IDisposable
    {
        readonly Timer timer=new Timer{Interval=15};
        readonly Func<int> read,maximum;readonly Action<int> apply;
        readonly Stopwatch clock=new Stopwatch();
        double position,target;
        public bool Running {get{return timer.Enabled;}}
        public SmoothWheel(Func<int> read,Func<int> maximum,Action<int> apply)
        {this.read=read;this.maximum=maximum;this.apply=apply;timer.Tick+=delegate {Advance();};}
        public void MoveBy(int amount)
        {
            if(amount==0) return;
            if(!timer.Enabled) position=target=read();
            target=Math.Max(0,Math.Min(maximum(),target+amount));
            Step(15);clock.Restart();if(Math.Abs(target-position)>.5) timer.Start();
        }
        void Step(double milliseconds)
        {
            target=Math.Max(0,Math.Min(maximum(),target));
            position+=(target-position)*(1-Math.Exp(-milliseconds/32));
            if(Math.Abs(target-position)<.5) {position=target;timer.Stop();}
            int next=(int)Math.Round(position);if(next!=read()) apply(next);
        }
        void Advance() {double elapsed=clock.Elapsed.TotalMilliseconds;clock.Restart();Step(elapsed);}
        public void Stop() {timer.Stop();clock.Reset();position=target=read();}
        internal void Finish() {timer.Stop();position=target=Math.Max(0,Math.Min(maximum(),target));apply((int)Math.Round(position));}
        public void Dispose() {timer.Dispose();}
    }
}
