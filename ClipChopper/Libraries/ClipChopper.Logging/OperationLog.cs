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
    AudioMetadata,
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

    public OperationLog(string? settingsDirectory)
    {
        try
        {
            if (settingsDirectory == null || !Path.IsPathFullyQualified(settingsDirectory))
            {
                return;
            }

            var path = Path.Combine(settingsDirectory, "logs", "operations.log");
            var version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
            var target = new FileTarget("operations")
            {
                FileName = Layout.FromLiteral(path),
                KeepFileOpen = false,
                ArchiveAboveSize = 1024 * 1024,
                MaxArchiveFiles = 3,
                Layout = "${date:universalTime=true:format=o} ${level} version=" + version + " ${message}",
            };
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

    public void Started(Operation stage) => Started(stage, save: null);

    public void Started(Operation stage, Guid? save) => Write(stage, "started", save);

    public void Succeeded(Operation stage) => Succeeded(stage, save: null);

    public void Succeeded(Operation stage, Guid? save) => Write(stage, "succeeded", save);

    public void Cancelled(Operation stage) => Cancelled(stage, save: null);

    public void Cancelled(Operation stage, Guid? save) => Write(stage, "cancelled", save);

    public void Failed(Operation stage, FailureReason reason) => Failed(stage, reason, save: null, error: null);

    public void Failed(Operation stage, FailureReason reason, Exception? error) => Failed(stage, reason, save: null, error);

    public void Failed(Operation stage, FailureReason reason, Guid save) => Failed(stage, reason, save, error: null);

    public void Failed(Operation stage, FailureReason reason, Guid? save, Exception? error)
    {
        Write(stage, "failed", save, reason, error, exitCode: null);
    }

    public void Failed(Operation stage, Exception error) => Failed(stage, error, save: null, exitCode: null);

    public void Failed(Operation stage, Exception error, Guid? save, int? exitCode)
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

    private void Write(Operation stage, string outcome, Guid? save) =>
        Write(stage, outcome, save, reason: null, error: null, exitCode: null);

    private void Write(
        Operation stage,
        string outcome,
        Guid? save,
        FailureReason? reason,
        Exception? error,
        int? exitCode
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
