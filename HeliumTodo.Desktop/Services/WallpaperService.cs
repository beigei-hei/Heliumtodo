// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using Avalonia.Media;
using HeliumTodo.Domain.Theming;

namespace HeliumTodo.Desktop.Services;

/// <summary>
/// 背景壁纸服务。
///
/// 0.5.0 起只支持静态图片：记住当前壁纸、把解码后的图和强调色暴露给界面。
/// 解码交给 <see cref="WallpaperDecoder"/>；界面怎么画是 XAML 的事。
/// </summary>
public sealed class WallpaperService : IDisposable
{
    private DecodedWallpaper? _decoded;
    private bool _disposed;

    /// <summary>壁纸状态变了（换了图或清空了）。界面收到后刷新绑定。</summary>
    public event EventHandler? Changed;

    /// <summary>当前该显示的图。没加载壁纸时是 null。</summary>
    public IImage? CurrentFrame => _decoded?.Frame;

    /// <summary>从壁纸里取出来的强调色。</summary>
    public AccentColor Accent { get; private set; } = AccentColor.Default;

    /// <summary>有没有加载成功。</summary>
    public bool IsLoaded => _decoded is not null;

    /// <summary>解码后的实际宽。</summary>
    public int PixelWidth => _decoded?.Width ?? 0;

    /// <summary>解码后的实际高。</summary>
    public int PixelHeight => _decoded?.Height ?? 0;

    /// <summary>当前壁纸文件的路径。</summary>
    public string? FilePath { get; private set; }

    /// <summary>加载失败的原因（成功时是 null）。</summary>
    public string? Error { get; private set; }

    /// <summary>
    /// 加载一张壁纸。
    ///
    /// 读文件 + 解码 + 缩放 + 模糊放在后台线程做，避免主线程卡住。
    /// </summary>
    /// <returns>成功返回 true。失败时 <see cref="Error"/> 里会有原因。</returns>
    public async Task<bool> LoadAsync(string path, int blurRadius, ThemeKind kind)
    {
        try
        {
            if (!File.Exists(path))
            {
                Error = $"找不到这个文件：{path}";
                Apply(null);
                return false;
            }

            // 这里特意【不】写 ConfigureAwait(false)：
            // 下面的 Apply() 会改界面绑定的属性、还要发事件给界面，
            // 必须回到界面线程上做，否则 Avalonia 会抛“跨线程访问”。
            var decoded = await Task.Run(() => WallpaperDecoder.DecodeFile(path, blurRadius, kind));

            Error = null;
            FilePath = path;
            Apply(decoded);
            return true;
        }
        catch (Exception ex)
        {
            // 壁纸坏了不该让整个程序起不来，退回“没有壁纸”的状态继续用就是了。
            Error = ex.Message;
            FilePath = path;
            Apply(null);
            return false;
        }
    }

    /// <summary>把当前壁纸撤掉（不影响磁盘上的文件）。</summary>
    public void Clear()
    {
        Error = null;
        FilePath = null;
        Apply(null);
    }

    /// <summary>换上新解码结果（或清空）。</summary>
    private void Apply(DecodedWallpaper? decoded)
    {
        _decoded = decoded;
        Accent = decoded?.Accent ?? AccentColor.Default;

        NotifyChanged();
    }

    private void NotifyChanged()
    {
        if (_disposed) return;

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        _decoded = null;
    }
}
