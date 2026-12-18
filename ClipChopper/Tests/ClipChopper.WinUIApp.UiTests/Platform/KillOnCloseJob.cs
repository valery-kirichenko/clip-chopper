using System.Diagnostics;
using System.Runtime.InteropServices;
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

    public static KillOnCloseJob Assign(Process process, string? name = null)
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

    public bool WaitForExit(Process editor, TimeSpan timeout, TimeSpan pollInterval)
    {
        var timer = Stopwatch.StartNew();
        if (!editor.WaitForExit(timeout))
        {
            return false;
        }

        // A child can outlive the editor.
        while (ActiveProcesses != 0)
        {
            if (timer.Elapsed >= timeout)
            {
                return false;
            }
            Thread.Sleep(pollInterval);
        }
        return true;
    }

    public void Terminate()
    {
        if (!PInvoke.TerminateJobObject(_handle, 1))
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.TerminateJobObject));
        }
    }

    public uint ActiveProcesses
    {
        get
        {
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
