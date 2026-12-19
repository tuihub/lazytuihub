namespace LazyTuiHub.Framework;

[Flags]
public enum AccessMode
{
    None = 0,
    Read = 1,
    Write = 2,
    Manage = 4,
    ReadWrite = Read | Write,
    All = Read | Write | Manage,
}
