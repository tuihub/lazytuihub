using System.Runtime.InteropServices;

namespace LazyTuiHub.Plugin.TuiHub.TransferFixture;

internal static class ReviewDriver
{
    private static readonly nint Library = NativeLibrary.Load(
        Path.Combine(Path.GetDirectoryName(typeof(ReviewDriver).Assembly.Location)!, "libWorkspaceReview.dylib")
    );

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ScheduleReview();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint MakeView();

    internal static void Schedule() =>
        Marshal.GetDelegateForFunctionPointer<ScheduleReview>(
            NativeLibrary.GetExport(Library, "schedule_workspace_review")
        )();

    internal static nint CreateView() =>
        Marshal.GetDelegateForFunctionPointer<MakeView>(NativeLibrary.GetExport(Library, "review_priority_view"))();
}
