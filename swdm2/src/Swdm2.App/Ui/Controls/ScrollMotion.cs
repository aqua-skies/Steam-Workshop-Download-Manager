using System.Diagnostics;
using System.Windows.Media;

namespace Swdm2.App.Ui.Controls;

/// <summary>Exact critically damped motion; retargeting retains both displayed position and velocity.</summary>
internal sealed class ScrollMotion
{
    private const double Frequency = 30;
    public double Position { get; private set; }
    public double Velocity { get; private set; }
    public double Target { get; private set; }
    public double Maximum { get; private set; }
    public bool IsSettled => Math.Abs(Position-Target) < 0.05 && Math.Abs(Velocity) < 1;
    public void Reset(double position,double maximum)
    {
        Maximum = Math.Max(0,maximum);
        Position = Target = Math.Clamp(position,0,Maximum);
        Velocity = 0;
    }
    public void SetBounds(double maximum)
    {
        Maximum = Math.Max(0,maximum);
        Target = Math.Clamp(Target,0,Maximum);
        Position = Math.Clamp(Position,0,Maximum);
        if ((Position <= 0 && Velocity < 0) || (Position >= Maximum && Velocity > 0)) Velocity = 0;
    }
    public void Retarget(double target) => Target = Math.Clamp(target,0,Maximum);
    public void Accumulate(double delta) => Retarget(Target+delta);
    public double Advance(double seconds)
    {
        if (seconds <= 0) return Position;
        var displacement = Position-Target;
        var coefficient = Velocity+Frequency*displacement;
        var decay = Math.Exp(-Frequency*seconds);
        var next = Target+(displacement+coefficient*seconds)*decay;
        Velocity = (Velocity-Frequency*coefficient*seconds)*decay;
        Position = Math.Clamp(next,0,Maximum);
        if ((Position <= 0 && Velocity < 0) || (Position >= Maximum && Velocity > 0)) Velocity = 0;
        if (IsSettled) { Position = Target; Velocity = 0; }
        return Position;
    }
}

/// <summary>One Rendering subscription for every currently moving viewer; no idle timer or permanent root.</summary>
internal static class SmoothScrollClock
{
    private static readonly HashSet<Func<double,bool>> Clients = new();
    internal static int ActiveCount => Clients.Count;
    internal static bool IsSubscribed { get; private set; }
    internal static double Now => (double)Stopwatch.GetTimestamp()/Stopwatch.Frequency;
    internal static void Add(Func<double,bool> client)
    {
        Clients.Add(client);
        if (IsSubscribed) return;
        CompositionTarget.Rendering += Rendering;
        IsSubscribed = true;
    }
    internal static void Remove(Func<double,bool> client)
    {
        Clients.Remove(client);
        if (Clients.Count != 0 || !IsSubscribed) return;
        CompositionTarget.Rendering -= Rendering;
        IsSubscribed = false;
    }
    private static void Rendering(object? sender,EventArgs e) => Pulse(Now);
    internal static void Pulse(double now)
    {
        foreach (var client in Clients.ToArray()) if (!client(now)) Remove(client);
    }
}
