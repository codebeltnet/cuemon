using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Cuemon.Runtime;

namespace Cuemon.Extensions.Runtime.Caching.Assets;
public class CountdownDependency : Dependency
{
    private readonly Stopwatch _elapsed = new();
    private readonly TimeSpan _duration;

    public CountdownDependency(TimeSpan duration) : base(_ => new List<IWatcher>(), true)
    {
        _duration = duration;
    }

    public override bool HasChanged => _elapsed.Elapsed >= _duration;

    public override Task StartAsync()
    {
        _elapsed.Start(); // the countdown begins when the cache starts the dependency; a repeated start has no effect
        return Task.CompletedTask;
    }
}
