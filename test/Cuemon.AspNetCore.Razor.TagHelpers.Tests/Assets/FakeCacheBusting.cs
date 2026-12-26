using System;
using Cuemon.AspNetCore.Configuration;

namespace Cuemon.AspNetCore.Razor.TagHelpers.Assets;
public class FakeCacheBusting : ICacheBusting
{
    public FakeCacheBusting() : this(Guid.Empty.ToString("N"))
    {
    }

    public FakeCacheBusting(string version)
    {
        Version = version;
    }

    public string Version { get; }
}
