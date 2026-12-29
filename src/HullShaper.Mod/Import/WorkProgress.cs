using System;
using System.Threading;

namespace HullShaper.Mod;

/// <summary>Progress of work on another thread, as the fraction done of the stage that it is at.</summary>
internal sealed class WorkProgress : IProgress<double>
{
    private volatile string _stage = "";
    private double _fraction;

    public string Stage => _stage;
    public double Fraction => Volatile.Read(ref _fraction);

    public IProgress<double> Begin(string stage)
    {
        Report(0);
        _stage = stage;
        return this;
    }

    public void Report(double value) => Volatile.Write(ref _fraction, value);
}
