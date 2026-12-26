namespace Center;

/// <summary>
/// 全应用的矢量图标：20×20 画布的 SVG path data（1.5 圆头描边线性风格）。
/// 侧栏导航图标经 <see cref="Converters.GeometryConverter"/> 转成几何后由导航主题
/// 随选中态换色；其余位置以 <see cref="Path"/> 呈现并直接绑定语义色 token，
/// 因此主题（明/暗）切换时颜色自动跟随。
/// </summary>
public static class Icons
{
    public const string Rocket =
        "M10 2.8 C11.9 4.4 12.9 6.6 12.9 9.2 L12.9 12.4 L7.1 12.4 L7.1 9.2 C7.1 6.6 8.1 4.4 10 2.8 Z " +
        "M7.1 10.2 L5 12.3 L5 14 L7.1 13.2 M12.9 10.2 L15 12.3 L15 14 L12.9 13.2 " +
        "M10 14.6 L10 17.2";

    public const string Layers =
        "M10 3 L17 6.5 L10 10 L3 6.5 Z M3 10 L10 13.5 L17 10 M3 13.5 L10 17 L17 13.5";

    public const string Puzzle =
        "M4.5 6.5 H8.8 V4.9 A1.9 1.9 0 0 1 12.6 4.9 V6.5 H15.5 A0.9 0.9 0 0 1 16.4 7.4 V9.9 H14.8 A1.9 1.9 0 0 0 14.8 13.7 H16.4 V16.4 A0.9 0.9 0 0 1 15.5 17.3 H4.5 A0.9 0.9 0 0 1 3.6 16.4 V7.4 A0.9 0.9 0 0 1 4.5 6.5 Z";

    public const string Dashboard =
        "M3.2 14.2 A7.8 7.8 0 1 1 16.8 14.2 M10 12.6 L13.4 8.4";

    public const string Compression =
        "M4.5 6.5 H15.5 V16.5 H4.5 Z M10 6.5 V8 M10 9.5 V11 M10 12.5 V13.4 M8.8 13.8 H11.2 V16.1 H8.8 Z";

    public const string Monitor =
        "M3.5 4.5 H16.5 V13 H3.5 Z M10 13 V16 M6.8 16.5 H13.2";

    public const string Terminal =
        "M3.5 4.5 H16.5 V15.5 H3.5 Z M6 8 L8.5 10 L6 12 M10.5 12.5 H14";

    public const string Settings =
        "M3 5.5 H5.3 M8.7 5.5 H17 M3 10 H11.3 M14.7 10 H17 M3 14.5 H7.3 M10.7 14.5 H17 " +
        "M7 3.8 A1.7 1.7 0 1 0 7 7.2 A1.7 1.7 0 1 0 7 3.8 " +
        "M13 8.3 A1.7 1.7 0 1 0 13 11.7 A1.7 1.7 0 1 0 13 8.3 " +
        "M9 12.8 A1.7 1.7 0 1 0 9 16.2 A1.7 1.7 0 1 0 9 12.8";

    public const string FolderOpen =
        "M3.5 16.5 V4.5 H8.3 L10.3 6.5 H16.5 V8.6 M3.5 16.5 L6 8.6 H18.2 L15.8 16.5 Z";

    public const string SourceCode =
        "M6.5 6 L3 10 L6.5 14 M13.5 6 L17 10 L13.5 14 M11.2 4.8 L8.8 15.2";

    public const string Refresh =
        "M16.5 10 A6.5 6.5 0 1 1 10 3.5 M10 3.5 L13.6 3.5 M10 3.5 L10 7.1";

    /// <summary>侧栏里每个样例分类的图标。</summary>
    public static string ForCategory(Samples.Category category) => category switch
    {
        Samples.Category.Core => Rocket,
        Samples.Category.Differential => Layers,
        Samples.Category.Extension => Puzzle,
        Samples.Category.Bowl => Dashboard,
        Samples.Category.Zip => Compression,
        Samples.Category.Drivelution => Monitor,
        _ => Terminal,
    };
}
