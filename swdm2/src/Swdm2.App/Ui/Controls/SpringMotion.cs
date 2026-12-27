namespace Swdm2.App.Ui.Controls;

internal readonly record struct SpringSample(double Position, double Velocity);

internal static class SpringMotion
{
    internal static SpringSample Sample(double position, double velocity, double target,
        double angularFrequency, double dampingRatio, double seconds)
    {
        if (!double.IsFinite(target)) target = 0;
        if (!double.IsFinite(position)) position = target;
        if (!double.IsFinite(velocity)) velocity = 0;
        if (double.IsPositiveInfinity(seconds)) return new(target, 0);
        if (!double.IsFinite(seconds) || seconds <= 0) return new(position, velocity);
        if (!double.IsFinite(angularFrequency) || angularFrequency <= 0 || !double.IsFinite(dampingRatio) || dampingRatio <= 0)
            return new(target, 0);
        var w = Math.Clamp(angularFrequency, 0.001, 10000);
        var z = Math.Clamp(dampingRatio, 0.001, 1000);
        var x = position - target;
        double y, v;
        if (Math.Abs(z - 1) < 1e-6)
        {
            var decay = Math.Exp(-w * seconds);
            if(decay == 0) return new(target,0);
            var b = velocity + w*x;
            y = (x+b*seconds)*decay;
            v = (velocity-w*b*seconds)*decay;
        }
        else if(z < 1)
        {
            var a=z*w;var d=w*Math.Sqrt(1-z*z);var decay=Math.Exp(-a*seconds);
            if(decay == 0) return new(target,0);
            var b=(velocity+a*x)/d;var c=Math.Cos(d*seconds);var s=Math.Sin(d*seconds);
            y=decay*(x*c+b*s);
            v=decay*(velocity*c-(a*b+d*x)*s);
        }
        else
        {
            var root=Math.Sqrt(z*z-1);var r1=-w/(z+root);var r2=-w*(z+root);
            var c1=(velocity-r2*x)/(r1-r2);var c2=x-c1;
            y=c1*Math.Exp(r1*seconds)+c2*Math.Exp(r2*seconds);
            v=r1*c1*Math.Exp(r1*seconds)+r2*c2*Math.Exp(r2*seconds);
        }
        return double.IsFinite(y)&&double.IsFinite(v)&&double.IsFinite(target+y)?new(target+y,v):new(target,0);
    }
}
