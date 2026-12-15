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

    public static KillOnCloseJob Assign(Process process)
    {
        var handle = PInvoke.CreateJobObject(null, null);
        if (handle.IsInvalid)
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.CreateJobObject));
        }

        try
        {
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

    public void Dispose()
    {
        _handle.Dispose();
    }
}
