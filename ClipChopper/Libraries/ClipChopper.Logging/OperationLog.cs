using System;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Reflection;
using NLog;
using NLog.Config;
using NLog.Layouts;
using NLog.Targets;

namespace ClipChopper.Logging;

public enum Operation
{
    Startup,
    SettingsLoad,
    FFmpegSetup,
    FFmpegInstall,
    FileOpen,
    Save,
    Trim,
    ShareCopy,
    Exit,
}

public enum FailureReason
{
    InvalidSettings,
    MissingBuild,
    EngineLoad,
    IncompatibleBuild,
    Timeout,
    Player,
    UnsupportedFile,
    EncoderUnavailable,
    FFmpegExit,
    AccessDenied,
    MissingFile,
    MissingFolder,
    DiskFull,
    FileAccess,
    InvalidData,
    InvalidSelection,
    UnknownBitrate,
    Network,
    Unexpected,
}

public sealed class OperationLog : IDisposable
{
    private readonly LogFactory? _factory;
    private readonly Logger? _logger;

    public OperationLog(string? settingsDirectory) : this(settingsDirectory, null)
    {
    }

    internal OperationLog(string? settingsDirectory, FileTarget? target)
    {
        try
        {
            if (settingsDirectory == null || !Path.IsPathFullyQualified(settingsDirectory))
            {
                return;
            }

            var path = Path.Combine(settingsDirectory, "logs", "operations.log");
            var version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
            target ??= new FileTarget("operations");
            target.FileName = Layout.FromLiteral(path);
            target.KeepFileOpen = false;
            target.ArchiveAboveSize = 1024 * 1024;
            target.MaxArchiveFiles = 3;
            target.Layout = "${date:universalTime=true:format=o} ${level} version=" + version + " ${message}";
            _factory = new LogFactory();
            var configuration = new LoggingConfiguration(_factory);
            configuration.AddRuleForAllLevels(target);
            _factory.Configuration = configuration;
            _logger = _factory.GetLogger(nameof(OperationLog));
        }
        catch (Exception)
        {
            // A broken log must not prevent startup.
        }
    }

    public void Started(Operation stage, Guid? save = null) => Write(stage, "started", save);

    public void Succeeded(Operation stage, Guid? save = null) => Write(stage, "succeeded", save);

    public void Cancelled(Operation stage, Guid? save = null) => Write(stage, "cancelled", save);

    public void Failed(Operation stage, FailureReason reason, Guid? save = null, Exception? error = null)
    {
        Write(stage, "failed", save, reason, error);
    }

    public void Failed(Operation stage, Exception error, Guid? save = null, int? exitCode = null)
    {
        var reason = error switch
        {
            _ when exitCode != null => FailureReason.FFmpegExit,
            UnauthorizedAccessException => FailureReason.AccessDenied,
            FileNotFoundException => FailureReason.MissingFile,
            DirectoryNotFoundException => FailureReason.MissingFolder,
            IOException { HResult: unchecked((int)0x80070070) or unchecked((int)0x80070027) } => FailureReason.DiskFull,
            IOException => FailureReason.FileAccess,
            InvalidDataException => FailureReason.InvalidData,
            ArgumentException or InvalidOperationException => FailureReason.InvalidSelection,
            HttpRequestException => FailureReason.Network,
            _ => FailureReason.Unexpected,
        };
        Write(stage, "failed", save, reason, error, exitCode);
    }

    private void Write(
        Operation stage,
        string outcome,
        Guid? save,
        FailureReason? reason = null,
        Exception? error = null,
        int? exitCode = null
    )
    {
        if (_logger == null)
        {
            return;
        }

        try
        {
            // Never pass the exception, a path or free text to the target.
            var message = $"{stage} {outcome}";
            if (save != null)
            {
                message += $" save={save:N}";
            }
            if (reason != null)
            {
                message += $" reason={reason}";
            }
            if (error != null)
            {
                message += $" exception={error.GetType().Name} hresult=0x{error.HResult:X8}";
                if (error is Win32Exception native)
                {
                    message += $" native={native.NativeErrorCode}";
                }
                if (error is HttpRequestException { StatusCode: { } status })
                {
                    message += $" http={(int)status}";
                }
            }
            if (exitCode != null)
            {
                message += $" exitCode={exitCode}";
            }

            _logger.Log(reason == null ? LogLevel.Info : LogLevel.Error, message);
        }
        catch (Exception)
        {
            // Keep the original result even if the disk is full.
        }
    }

    public void Dispose()
    {
        try
        {
            _factory?.Dispose();
        }
        catch (Exception)
        {
            // A target can fail when it closes the file.
        }
    }
}
