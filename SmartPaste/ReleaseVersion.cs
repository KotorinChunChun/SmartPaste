namespace SmartPaste;

internal static class ReleaseVersion
{
    // EXEの初回版は3成分、訂正版は4成分で表示する。
    internal static string Format(Version version) => version.ToString(version.Revision > 0 ? 4 : 3);
}
