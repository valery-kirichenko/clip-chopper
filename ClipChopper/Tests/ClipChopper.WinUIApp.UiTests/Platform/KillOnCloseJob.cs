using System.Diagnostics;
using System.Runtime.InteropServices;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.System.JobObjects;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal sealed class KillOnCloseJob : IDisposable
{
    private readonly SafeFileHandle _handle;

    private KillOnCloseJob(SafeFileHandle handle)
    {
        _handle = handle;
    }

    public static KillOnCloseJob AssignHost(Process host) => Assign(host, @"Local\ClipChopper.UiTests");

    public static KillOnCloseJob Assign(Process editor) => Assign(editor, null);

    private static KillOnCloseJob Assign(Process process, string? name)
    {
        var handle = PInvoke.CreateJobObject(null, name);
        var error = Marshal.GetLastPInvokeError();
        if (handle.IsInvalid)
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.CreateJobObject));
        }

        try
        {
            if (name != null && error == 183) // ERROR_ALREADY_EXISTS
            {
                throw new InvalidOperationException("Another Clip Chopper test host is still running.");
            }

            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
            var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref info, 1));
            if (!PInvoke.SetInformationJobObject(handle, JOBOBJECTINFOCLASS.JobObjectExtendedLimitInformation, bytes))
            {
                throw Win32Errors.CreateFromLastCall(nameof(PInvoke.SetInformationJobObject));
            }

            if (!PInvoke.AssignProcessToJobObject(handle, process.SafeHandle))
            {
                throw Win32Errors.CreateFromLastCall(nameof(PInvoke.AssignProcessToJobObject));
            }

            return new KillOnCloseJob(handle);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    public bool WaitForChildren(TimeSpan timeout, TimeSpan pollInterval)
    {
        // The test host itself stays in the job between tests.
        return WaitForCount(1, timeout, pollInterval);
    }

    public void WaitForShutdown(Process editor, string? settingsDirectory, TimeSpan timeout, TimeSpan pollInterval)
    {
        if (WaitForExit(editor, timeout, pollInterval))
        {
            EditorExit.Check(editor.Id, editor.ExitCode, settingsDirectory, TestPaths.ArtifactsDir);
            return;
        }

        // The editor may already have failed while a child kept the job alive.
        var exitCode = editor.HasExited ? editor.ExitCode : 0;
        Terminate();
        var message = WaitForExit(editor, timeout, pollInterval)
            ? "The editor or a child process needed a forced stop."
            : "The editor job is still active after a forced stop.";
        if (exitCode != 0)
        {
            var failure = EditorExit.Failure(editor.Id, exitCode, settingsDirectory, TestPaths.ArtifactsDir);
            throw new TimeoutException($"{message} {failure.Message}", failure);
        }
        throw new TimeoutException(message);
    }

    private bool WaitForExit(Process editor, TimeSpan timeout, TimeSpan pollInterval)
    {
        var timer = Stopwatch.StartNew();
        if (!editor.WaitForExit(timeout))
        {
            return false;
        }

        return WaitForCount(0, timeout - timer.Elapsed, pollInterval);
    }

    private bool WaitForCount(uint maximum, TimeSpan timeout, TimeSpan pollInterval)
    {
        var timer = Stopwatch.StartNew();
        while (ActiveProcesses > maximum)
        {
            if (timer.Elapsed >= timeout)
            {
                return false;
            }
            Thread.Sleep(pollInterval);
        }
        return true;
    }

    private void Terminate()
    {
        // Process.Kill cannot reach surviving children after the editor exits. Keep the handle to check the job again.
        if (!PInvoke.TerminateJobObject(_handle, 1))
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.TerminateJobObject));
        }
    }

    private uint ActiveProcesses
    {
        get
        {
            // Process.WaitForExit only covers the parent. The job still tracks its descendants.
            var info = new JOBOBJECT_BASIC_ACCOUNTING_INFORMATION();
            var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref info, 1));
            if (!PInvoke.QueryInformationJobObject(_handle, JOBOBJECTINFOCLASS.JobObjectBasicAccountingInformation, bytes, out _))
            {
                throw Win32Errors.CreateFromLastCall(nameof(PInvoke.QueryInformationJobObject));
            }
            return info.ActiveProcesses;
        }
    }

    public void Dispose()
    {
        _handle.Dispose();
    }
}
