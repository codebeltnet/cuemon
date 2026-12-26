using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Cuemon;
internal sealed class EnvironmentInfo
{
    public override string ToString()
    {
        var builder = new StringBuilder();
        try
        {
            var targetPlatform = Assembly.GetEntryAssembly()?.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName ?? RuntimeInformation.FrameworkDescription;
            builder.Append(FormattableString.Invariant($"CommandLine: {ExceptionInsights.Fold(Environment.CommandLine)}"));
            builder.Append(Environment.NewLine);
            builder.Append(FormattableString.Invariant($"Is64BitOperatingSystem: {Environment.Is64BitOperatingSystem}"));
            builder.Append(Environment.NewLine);
            builder.Append(FormattableString.Invariant($"Is64BitProcess: {Environment.Is64BitProcess}"));
            builder.Append(Environment.NewLine);
            builder.Append(FormattableString.Invariant($"MachineName: {ExceptionInsights.Fold(Environment.MachineName)}"));
            builder.Append(Environment.NewLine);
            builder.Append(FormattableString.Invariant($"OperatingSystem: {Environment.OSVersion}"));
            builder.Append(Environment.NewLine);
            builder.Append(FormattableString.Invariant($"ProcessorCount: {Environment.ProcessorCount}"));
            builder.Append(Environment.NewLine);
            builder.Append(FormattableString.Invariant($"TargetPlatform: {ExceptionInsights.Fold(targetPlatform)}"));
        }
        catch (Exception)
        {
            // ignore platform exceptions and the likes hereof
        }
        return builder.ToString();
    }
}
