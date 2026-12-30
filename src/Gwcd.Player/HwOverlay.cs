using System.Globalization;
using System.Runtime.InteropServices;
using Gwcd.Core.Protocol;

namespace Gwcd.Player;

internal static unsafe partial class HwOverlay
{
    public static volatile bool Enabled;
    public static volatile bool ShowFps;

    private static ulong _prevIdle, _prevKernel, _prevUser;
    private static long _lastSampleMs = -5000, _lastConfigCheckMs = -5000;
    private static int _cpuVal, _gpuVal, _ramVal;
    private static bool _gdipInit, _gpuInit;
    private static nuint _gdipToken;
    private static IntPtr _pdhQuery, _pdhCounter;

    private static string _fontName = "Segoe UI";
    private static float _fontSize = 22f, _boxWidth = 160f, _boxHeight = 46f;
    private static bool _fontBold = true;
    private static uint _textColor = 0xFFFFFFFF, _bgColor = 0xB4000000;
    private static bool _cpuOn = true, _gpuOn = true, _ramOn = false;
    private static float _cpuX = 240f, _cpuY = 90f, _gpuX = 240f, _gpuY = 390f, _ramX = 240f, _ramY = 240f;
    private static string _cpuFmt = "CPU {v}%", _gpuFmt = "GPU {v}%", _ramFmt = "RAM {v}%";
    private static bool _customTextEnabled, _customTextBold = true;
    private static string _customText = "", _customTextFont = "Segoe UI";
    private static float _customTextX = 240f, _customTextY = 240f, _customTextSize = 28f;
    private static uint _customTextColor = 0xFFFFFFFF;
    private static DateTime _lastWriteTime;

    public static ReadOnlySpan<byte> ProcessFrame(ReadOnlySpan<byte> jpegBytes, long nowMs)
    {
        if (nowMs - _lastConfigCheckMs >= 500) { _lastConfigCheckMs = nowMs; ReloadConfigIfNeeded(); }
        if (!Enabled) return jpegBytes;
        EnsureGdiPlus();
        if (!_gdipInit) return jpegBytes;

        if (nowMs - _lastSampleMs >= 1000)
        {
            _lastSampleMs = nowMs;
            if (_cpuOn) _cpuVal = ReadCpuPercent();
            if (_gpuOn) _gpuVal = ReadGpuPercent();
            if (_ramOn) _ramVal = ReadRamPercent();
            SampleExtendedSensors();
        }
        return DrawOverlayOnJpeg(jpegBytes);
    }

    private static void ReloadConfigIfNeeded()
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GWCD", "overlay.txt");
        if (!File.Exists(path)) return;
        var writeTime = File.GetLastWriteTimeUtc(path);
        if (writeTime == _lastWriteTime) return;
        _lastWriteTime = writeTime;
        byte bgAlpha = 180; string rawBgHex = "#000000";
        foreach (var rawLine in File.ReadAllLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || !line.Contains('=')) continue;
            var p = line.Split('=', 2); var k = p[0].Trim().Trim('\uFEFF').ToLowerInvariant(); var v = p[1].Trim();
            switch (k)
            {
                case "ativo": Enabled = v.Equals("sim", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                case "fonte": if (!string.IsNullOrWhiteSpace(v)) _fontName = v; break;
                case "tamanho": if (float.TryParse(v, CultureInfo.InvariantCulture, out var sz)) _fontSize = Math.Clamp(sz, 8f, 120f); break;
                case "negrito": _fontBold = v.Equals("sim", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                case "largurafundo": if (float.TryParse(v, CultureInfo.InvariantCulture, out var bw)) _boxWidth = Math.Max(0f, bw); break;
                case "alturafundo": if (float.TryParse(v, CultureInfo.InvariantCulture, out var bh)) _boxHeight = Math.Max(0f, bh); break;
                case "cortexto": _textColor = ParseColor(v, 255, 0xFFFFFFFF); break;
                case "corfundo": rawBgHex = v; break;
                case "opacidadefundo": if (byte.TryParse(v, out var al)) bgAlpha = al; break;
                case "cpuativo": _cpuOn = v.Equals("sim", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                case "cpux": if (float.TryParse(v, CultureInfo.InvariantCulture, out var cx)) _cpuX = cx; break;
                case "cpuy": if (float.TryParse(v, CultureInfo.InvariantCulture, out var cy)) _cpuY = cy; break;
                case "cpufmt": _cpuFmt = v; break;
                case "gpuativo": _gpuOn = v.Equals("sim", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                case "gpux": if (float.TryParse(v, CultureInfo.InvariantCulture, out var gx)) _gpuX = gx; break;
                case "gpuy": if (float.TryParse(v, CultureInfo.InvariantCulture, out var gy)) _gpuY = gy; break;
                case "gpufmt": _gpuFmt = v; break;
                case "ramativo": _ramOn = v.Equals("sim", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                case "ramx": if (float.TryParse(v, CultureInfo.InvariantCulture, out var rx)) _ramX = rx; break;
                case "ramy": if (float.TryParse(v, CultureInfo.InvariantCulture, out var ry)) _ramY = ry; break;
                case "ramfmt": _ramFmt = v; break;
                case "texto_ativo": _customTextEnabled = v.Equals("sim", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                case "texto_conteudo": _customText = v; break;
                case "texto_x": if (float.TryParse(v, CultureInfo.InvariantCulture, out var tx)) _customTextX = Math.Clamp(tx, 0f, 480f); break;
                case "texto_y": if (float.TryParse(v, CultureInfo.InvariantCulture, out var ty)) _customTextY = Math.Clamp(ty, 0f, 480f); break;
                case "texto_tamanho": if (float.TryParse(v, CultureInfo.InvariantCulture, out var tsz)) _customTextSize = Math.Clamp(tsz, 8f, 160f); break;
                case "texto_fonte": if (!string.IsNullOrWhiteSpace(v)) _customTextFont = v.Trim(); break;
                case "texto_negrito": _customTextBold = v.Equals("sim", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                case "texto_cor": _customTextColor = ParseColor(v, 255, 0xFFFFFFFF); break;
                default: ApplyOverlayKey(k, v); break;
            }
        }
        _bgColor = ParseColor(rawBgHex, bgAlpha, 0xB4000000);
    }

    private static uint ParseColor(string hex, byte alpha, uint fallback) { hex = hex.TrimStart('#'); return hex.Length == 6 && uint.TryParse(hex, NumberStyles.HexNumber, null, out uint rgb) ? ((uint)alpha << 24) | rgb : fallback; }
    private static int ReadCpuPercent() { if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0; ulong i = idle.ToUInt64(), k = kernel.ToUInt64(), u = user.ToUInt64(); ulong dIdle = i - _prevIdle, dTotal = (k - _prevKernel) + (u - _prevUser); _prevIdle = i; _prevKernel = k; _prevUser = u; return dTotal == 0 ? 0 : Math.Clamp((int)Math.Round(100.0 * (dTotal - dIdle) / dTotal), 0, 100); }
    private static int ReadRamPercent() { var mem = new MEMORYSTATUSEX { dwLength = (uint)sizeof(MEMORYSTATUSEX) }; return GlobalMemoryStatusEx(ref mem) ? (int)mem.dwMemoryLoad : 0; }
    private static int ReadGpuPercent() { if (!_gpuInit) { _gpuInit = true; if (PdhOpenQueryW(IntPtr.Zero, IntPtr.Zero, out _pdhQuery) == 0) PdhAddEnglishCounterW(_pdhQuery, "\\GPU Engine(*engtype_3D)\\Utilization Percentage", IntPtr.Zero, out _pdhCounter); } if (_pdhQuery == IntPtr.Zero || _pdhCounter == IntPtr.Zero) return 0; PdhCollectQueryData(_pdhQuery); return PdhGetFormattedCounterValue(_pdhCounter, 0x00000200, out _, out var val) == 0 ? Math.Clamp((int)Math.Round(val.doubleValue), 0, 100) : 0; }
    private static void EnsureGdiPlus() { if (_gdipInit) return; var input = new GdiplusStartupInput { GdiplusVersion = 1 }; if (GdiplusStartup(out _gdipToken, ref input, IntPtr.Zero) == 0) _gdipInit = true; }
    private static ReadOnlySpan<byte> DrawOverlayOnJpeg(ReadOnlySpan<byte> srcJpeg)
    {
        if (!_cpuOn && !_gpuOn && !_ramOn && !_customTextEnabled && !HasAnyExtendedEnabled()) return srcJpeg;
        IntPtr hMemIn = GlobalAlloc(0x0002, (nuint)srcJpeg.Length);
        if (hMemIn == IntPtr.Zero) return srcJpeg;
        srcJpeg.CopyTo(new Span<byte>((void*)GlobalLock(hMemIn), srcJpeg.Length));
        GlobalUnlock(hMemIn);
        if (CreateStreamOnHGlobal(hMemIn, true, out IntPtr stmIn) != 0) { GlobalFree(hMemIn); return srcJpeg; }

        IntPtr srcBmp = IntPtr.Zero, bitmap = IntPtr.Zero, graphics = IntPtr.Zero, brushBg = IntPtr.Zero, brushTxt = IntPtr.Zero, fontFamily = IntPtr.Zero, font = IntPtr.Zero, format = IntPtr.Zero, stmOut = IntPtr.Zero; IntPtr scan0 = Marshal.AllocHGlobal(480 * 480 * 3);
        try
        {
            if (GdipCreateBitmapFromStream(stmIn, out srcBmp) != 0) return srcJpeg; if (GdipCreateBitmapFromScan0(480, 480, 480 * 3, 0x00021808, scan0, out bitmap) != 0 || GdipGetImageGraphicsContext(bitmap, out graphics) != 0) return srcJpeg; GdipDrawImageRectI(graphics, srcBmp, 0, 0, 480, 480);
            GdipSetSmoothingMode(graphics, 4); GdipSetTextRenderingHint(graphics, 4);

            fixed (char* famName = _fontName) GdipCreateFontFamilyFromName(famName, IntPtr.Zero, out fontFamily);
            if (fontFamily == IntPtr.Zero) { fixed (char* fb = "Arial") GdipCreateFontFamilyFromName(fb, IntPtr.Zero, out fontFamily); }
            GdipCreateFont(fontFamily, _fontSize, _fontBold ? 1 : 0, 2, out font);
            GdipCreateStringFormat(0, 0, out format); GdipSetStringFormatAlign(format, 1); GdipSetStringFormatLineAlign(format, 1);
            if ((_bgColor >> 24) > 0 && _boxWidth > 0 && _boxHeight > 0) GdipCreateSolidFill(_bgColor, out brushBg);
            GdipCreateSolidFill(_textColor, out brushTxt);

            void DrawItem(string txt, float x, float y)
            {
                if (brushBg != IntPtr.Zero) GdipFillRectangle(graphics, brushBg, x - (_boxWidth / 2f), y - (_boxHeight / 2f), _boxWidth, _boxHeight);
                float dw = _boxWidth > 0 ? _boxWidth : 240f, dh = _boxHeight > 0 ? _boxHeight : 80f;
                var r = new RectF { X = x - (dw / 2f), Y = y - (dh / 2f), Width = dw, Height = dh };
                fixed (char* pText = txt) GdipDrawString(graphics, pText, txt.Length, font, ref r, format, brushTxt);
            }

            if (_cpuOn) DrawItem(_cpuFmt.Replace("{v}", _cpuVal.ToString()), _cpuX, _cpuY);
            if (_gpuOn) DrawItem(_gpuFmt.Replace("{v}", _gpuVal.ToString()), _gpuX, _gpuY);
                        if (_ramOn) DrawItem(_ramFmt.Replace("{v}", _ramVal.ToString()), _ramX, _ramY);
            if (_customTextEnabled && !string.IsNullOrWhiteSpace(_customText))
            {
                IntPtr cff = IntPtr.Zero, cfn = IntPtr.Zero, cbr = IntPtr.Zero, csf = IntPtr.Zero;
                try
                {
                    fixed (char* pFam = _customTextFont) GdipCreateFontFamilyFromName(pFam, IntPtr.Zero, out cff);
                    if (cff == IntPtr.Zero)
                    {
                        fixed (char* pFb = "Arial") GdipCreateFontFamilyFromName(pFb, IntPtr.Zero, out cff);
                    }
                    if (cff != IntPtr.Zero)
                    {
                        GdipCreateFont(cff, _customTextSize, _customTextBold ? 1 : 0, 2, out cfn);
                        GdipCreateSolidFill(_customTextColor, out cbr);
                        GdipCreateStringFormat(0, 0, out csf);
                        if (csf != IntPtr.Zero)
                        {
                            GdipSetStringFormatAlign(csf, 1);
                            GdipSetStringFormatLineAlign(csf, 1);
                        }
                        float boxW = 460f, boxH = Math.Max(60f, _customTextSize * 2.2f);
                        var box = new RectF
                        {
                            X = _customTextX - (boxW / 2f),
                            Y = _customTextY - (boxH / 2f),
                            Width = boxW,
                            Height = boxH
                        };
                        if (cfn != IntPtr.Zero && cbr != IntPtr.Zero)
                        {
                            fixed (char* pTxt = _customText)
                                GdipDrawString(graphics, pTxt, _customText.Length, cfn, ref box, csf, cbr);
                        }
                    }
                }
                finally
                {
                    if (csf != IntPtr.Zero) GdipDeleteStringFormat(csf);
                    if (cbr != IntPtr.Zero) GdipDeleteBrush(cbr);
                    if (cfn != IntPtr.Zero) GdipDeleteFont(cfn);
                    if (cff != IntPtr.Zero) GdipDeleteFontFamily(cff);
                }
            }
            DrawExtendedSensors(graphics, (txt, x, y, fam, sz, col) =>
        {
            if (string.IsNullOrEmpty(txt)) return;
            IntPtr ff = IntPtr.Zero, fn = IntPtr.Zero, br = IntPtr.Zero;
            try
            {
                var r = new RectF { X = x - 65f, Y = y - 22f, Width = 130f, Height = 44f };
                bool famOk = false; unsafe { fixed (char* pFam = fam) { famOk = GdipCreateFontFamilyFromName(pFam, IntPtr.Zero, out ff) == 0 && ff != IntPtr.Zero; } } if (famOk)
                {
                    if (GdipCreateFont(ff, sz > 0 ? sz : 18f, 1, 2, out fn) == 0 && fn != IntPtr.Zero)
                    {
                        if (GdipCreateSolidFill(col, out br) == 0 && br != IntPtr.Zero)
                        {
                            IntPtr sf = IntPtr.Zero;
                            try
                            {
                                GdipCreateStringFormat(0, 0, out sf);
                                if (sf != IntPtr.Zero)
                                {
                                    GdipSetStringFormatAlign(sf, 1);
                                    GdipSetStringFormatLineAlign(sf, 1);
                                }
                                var box = new RectF { X = x - 75f, Y = y - 24f, Width = 150f, Height = 48f };
                                unsafe
                                {
                                    fixed (char* p = txt)
                                    {
                                        GdipDrawString(graphics, p, txt.Length, fn, ref box, sf, br);
                                    }
                                }
                            }
                            finally
                            {
                                if (sf != IntPtr.Zero) GdipDeleteStringFormat(sf);
                            }
                            GdipDeleteBrush(br);
                        }
                        GdipDeleteFont(fn);
                    }
                    GdipDeleteFontFamily(ff);
                }
            }
            catch { }
        });

            if (CreateStreamOnHGlobal(IntPtr.Zero, true, out stmOut) != 0) return srcJpeg;
            Guid jpegClsid = new("557CF401-1A04-11D3-9A73-0000F81EF32E");
            int q = 60;
            var ep = new EncoderParams64 { Count = 1, Guid = new Guid("1D5BE4B5-FA4A-452D-9CDD-5DB35105E7EB"), NumberOfValues = 1, Type = 4, Value = (IntPtr)(&q) };
            if (GdipSaveImageToStream(bitmap, stmOut, ref jpegClsid, (IntPtr)(&ep)) != 0 || GetHGlobalFromStream(stmOut, out IntPtr hMemOut) != 0) return srcJpeg;
            nuint size = GlobalSize(hMemOut);
            if ((int)size > LcdProtocol.MaxFrameBytes) return srcJpeg;
            var result = new byte[(int)size];
            new ReadOnlySpan<byte>((void*)GlobalLock(hMemOut), (int)size).CopyTo(result); GlobalUnlock(hMemOut);
            return result;
        }
        finally
        {
            if (brushTxt != IntPtr.Zero) GdipDeleteBrush(brushTxt); if (brushBg != IntPtr.Zero) GdipDeleteBrush(brushBg);
            if (font != IntPtr.Zero) GdipDeleteFont(font); if (fontFamily != IntPtr.Zero) GdipDeleteFontFamily(fontFamily);
            if (format != IntPtr.Zero) GdipDeleteStringFormat(format); if (graphics != IntPtr.Zero) GdipDeleteGraphics(graphics);
            if (srcBmp != IntPtr.Zero) GdipDisposeImage(srcBmp); if (bitmap != IntPtr.Zero) GdipDisposeImage(bitmap); Marshal.FreeHGlobal(scan0); if (stmOut != IntPtr.Zero) Marshal.Release(stmOut); if (stmIn != IntPtr.Zero) Marshal.Release(stmIn);
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct FILETIME { public uint dwLowDateTime, dwHighDateTime; public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime; }
    [StructLayout(LayoutKind.Sequential)] private struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
    [StructLayout(LayoutKind.Sequential)] private struct GdiplusStartupInput { public uint GdiplusVersion; public IntPtr DebugEventCallback; public int SuppressBackgroundThread, SuppressExternalCodecs; }
    [StructLayout(LayoutKind.Sequential)] private struct RectF { public float X, Y, Width, Height; }
    [StructLayout(LayoutKind.Explicit)] private struct PDH_FMT_COUNTERVALUE { [FieldOffset(0)] public uint CStatus; [FieldOffset(8)] public double doubleValue; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] private struct EncoderParams64 { [FieldOffset(0)] public ulong Count; [FieldOffset(8)] public Guid Guid; [FieldOffset(24)] public uint NumberOfValues; [FieldOffset(28)] public uint Type; [FieldOffset(32)] public IntPtr Value; }

    [LibraryImport("pdh.dll")] private static partial int PdhOpenQueryW(IntPtr dataSource, IntPtr userData, out IntPtr query);
    [LibraryImport("pdh.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial int PdhAddEnglishCounterW(IntPtr query, string path, IntPtr userData, out IntPtr counter);
    [LibraryImport("pdh.dll")] private static partial int PdhCollectQueryData(IntPtr query);
    [LibraryImport("pdh.dll")] private static partial int PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out PDH_FMT_COUNTERVALUE value);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    [LibraryImport("kernel32.dll")] private static partial IntPtr GlobalAlloc(uint uFlags, nuint dwBytes);
    [LibraryImport("kernel32.dll")] private static partial IntPtr GlobalLock(IntPtr hMem);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool GlobalUnlock(IntPtr hMem);
    [LibraryImport("kernel32.dll")] private static partial IntPtr GlobalFree(IntPtr hMem);
    [LibraryImport("kernel32.dll")] private static partial nuint GlobalSize(IntPtr hMem);
    [LibraryImport("ole32.dll")] private static partial int CreateStreamOnHGlobal(IntPtr hGlobal, [MarshalAs(UnmanagedType.Bool)] bool fDeleteOnRelease, out IntPtr ppstm);
    [LibraryImport("ole32.dll")] private static partial int GetHGlobalFromStream(IntPtr pstm, out IntPtr phglobal);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusStartup(out nuint token, ref GdiplusStartupInput input, IntPtr output);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusCreateBitmapFromStream(IntPtr stream, out IntPtr bitmap);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusGetImageGraphicsContext(IntPtr image, out IntPtr graphics);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusSetSmoothingMode(IntPtr graphics, int mode);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusSetTextRenderingHint(IntPtr graphics, int mode);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusCreateSolidFill(uint color, out IntPtr brush);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusFillRectangle(IntPtr graphics, IntPtr brush, float x, float y, float width, float height);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusCreateFontFamilyFromName(char* name, IntPtr fontCollection, out IntPtr fontFamily);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusCreateFont(IntPtr fontFamily, float emSize, int style, int unit, out IntPtr font);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusCreateStringFormat(int formatAttributes, int language, out IntPtr format);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusSetStringFormatAlign(IntPtr format, int align);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusSetStringFormatLineAlign(IntPtr format, int align);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusDrawString(IntPtr graphics, char* str, int length, IntPtr font, ref RectF layoutRect, IntPtr stringFormat, IntPtr brush);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusDeleteBrush(IntPtr brush);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusDeleteStringFormat(IntPtr format);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusDeleteFont(IntPtr font);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusDeleteFontFamily(IntPtr fontFamily);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusDeleteGraphics(IntPtr graphics);
    [LibraryImport("gdiplus.dll")] private static partial int GdiplusDisposeImage(IntPtr image);

    [LibraryImport("gdiplus.dll")] private static partial int GdipCreateBitmapFromStream(IntPtr stream, out IntPtr bitmap);
    [LibraryImport("gdiplus.dll")] private static partial int GdipGetImageGraphicsContext(IntPtr image, out IntPtr graphics);
    [LibraryImport("gdiplus.dll")] private static partial int GdipSetSmoothingMode(IntPtr graphics, int mode);
    [LibraryImport("gdiplus.dll")] private static partial int GdipSetTextRenderingHint(IntPtr graphics, int mode);
    [LibraryImport("gdiplus.dll")] private static partial int GdipCreateSolidFill(uint color, out IntPtr brush);
    [LibraryImport("gdiplus.dll")] private static partial int GdipFillRectangle(IntPtr graphics, IntPtr brush, float x, float y, float width, float height);
    [LibraryImport("gdiplus.dll")] private static partial int GdipCreateFontFamilyFromName(char* name, IntPtr fontCollection, out IntPtr fontFamily);
    [LibraryImport("gdiplus.dll")] private static partial int GdipCreateFont(IntPtr fontFamily, float emSize, int style, int unit, out IntPtr font);
    [LibraryImport("gdiplus.dll")] private static partial int GdipCreateStringFormat(int formatAttributes, int language, out IntPtr format);
    [LibraryImport("gdiplus.dll")] private static partial int GdipSetStringFormatAlign(IntPtr format, int align);
    [LibraryImport("gdiplus.dll")] private static partial int GdipSetStringFormatLineAlign(IntPtr format, int align);
    [LibraryImport("gdiplus.dll")] private static partial int GdipDrawString(IntPtr graphics, char* str, int length, IntPtr font, ref RectF layoutRect, IntPtr stringFormat, IntPtr brush);
    [LibraryImport("gdiplus.dll")] private static partial int GdipSaveImageToStream(IntPtr image, IntPtr stream, ref Guid clsidEncoder, IntPtr encoderParams);
    [LibraryImport("gdiplus.dll")] private static partial int GdipDeleteBrush(IntPtr brush);
    [LibraryImport("gdiplus.dll")] private static partial int GdipDeleteStringFormat(IntPtr format);
    [LibraryImport("gdiplus.dll")] private static partial int GdipDeleteFont(IntPtr font);
    [LibraryImport("gdiplus.dll")] private static partial int GdipDeleteFontFamily(IntPtr fontFamily);
    [LibraryImport("gdiplus.dll")] private static partial int GdipDeleteGraphics(IntPtr graphics);
    [LibraryImport("gdiplus.dll")] private static partial int GdipCreateBitmapFromScan0(int width, int height, int stride, int format, IntPtr scan0, out IntPtr bitmap);
    [LibraryImport("gdiplus.dll")] private static partial int GdipDrawImageRectI(IntPtr graphics, IntPtr image, int x, int y, int width, int height);
    [LibraryImport("gdiplus.dll")] private static partial int GdipDisposeImage(IntPtr image);
private static DateTime _lastExtSample = DateTime.MinValue;
    private static void SampleExtendedSensors()
    {
        if (!HasAnyExtendedEnabled()) return;
        if ((DateTime.UtcNow - _lastExtSample).TotalMilliseconds < 900) return;
        _lastExtSample = DateTime.UtcNow;
        try
        {
            var nv = HwSensors.ReadNvidiaGpu();
            SetExtendedValues(nv.PowerW, nv.TempC, HwSensors.ReadCpuTempC());
        }
        catch { }
    }
    private static void DrawExtendedSensors(IntPtr graphics, Action<string, float, float, string, float, uint> drawItem)
    {
        if (!HasAnyExtendedEnabled()) return;
        DrawExtended((txt, x, y, fn, sz, col) => drawItem(txt, x, y, string.IsNullOrWhiteSpace(fn) ? "Segoe UI" : fn, sz, col));
    }
}



