namespace Gwcd.Player;

internal static unsafe partial class HwOverlay
{
    internal static float _gpuPowerW;
    internal static int _gpuUtilPct;
    private static int _gpuTempC, _cpuTempC;

    internal static bool _gpuPowerOn, _gpuTempOn, _cpuTempOn;
    internal static float _gpuPowerX = 240f, _gpuPowerY = 330f;
    internal static float _gpuTempX = 240f, _gpuTempY = 440f;
    internal static float _cpuTempX = 240f, _cpuTempY = 140f;

    internal static string _gpuPowerFmt = "{v:0.0} W";
    internal static string _gpuTempFmt = "GPU {v}C";
    internal static string _cpuTempFmt = "CPU {v}C";

    internal static string _gpuPowerFont = "", _gpuTempFont = "", _cpuTempFont = "";
    internal static float _gpuPowerSize, _gpuTempSize, _cpuTempSize;
    internal static uint _gpuPowerColor, _gpuTempColor, _cpuTempColor;

    internal static bool _psuEstOn;
    internal static float _psuEstX = 240f, _psuEstY = 285f;
    internal static string _psuEstFmt = "PSU ~{v:0.0} W";
    internal static bool HasAnyExtendedEnabled() => _gpuPowerOn || _gpuTempOn || _cpuTempOn || _psuEstOn;

    internal static void ApplyOverlayKey(string key, string value)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        static bool IsYes(string v) => v.Equals("sim", StringComparison.OrdinalIgnoreCase) || v == "1";
        static uint ParseColor(string v, byte defR, byte defG, System.IFormatProvider fmt)
        {
            if (!string.IsNullOrWhiteSpace(v))
            {
                var h = v.Trim().TrimStart('#');
                if (h.Length == 6 && uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, fmt, out var rgb))
                    return 0xFF000000u | rgb;
            }
            return 0xFF000000u | ((uint)defR << 16) | ((uint)defG << 8);
        }
        float f;
        switch (key)
        {
            case "gpupowerativo": _gpuPowerOn = IsYes(value); break;
            case "gpupowerx": if (float.TryParse(value, inv, out f)) _gpuPowerX = f; break;
            case "gpupowery": if (float.TryParse(value, inv, out f)) _gpuPowerY = f; break;
            case "gpupowerfmt": _gpuPowerFmt = value; break;
            case "gpupowerfonte": _gpuPowerFont = value; break;
            case "gpupowertamanho": if (float.TryParse(value, inv, out f)) _gpuPowerSize = f; break;
            case "gpupowercor": _gpuPowerColor = ParseColor(value, 0, 220, inv); break;

            case "gputempativo": _gpuTempOn = IsYes(value); break;
            case "gputempx": if (float.TryParse(value, inv, out f)) _gpuTempX = f; break;
            case "gputempy": if (float.TryParse(value, inv, out f)) _gpuTempY = f; break;
            case "gputempfmt": _gpuTempFmt = value; break;
            case "gputempfonte": _gpuTempFont = value; break;
            case "gputemptamanho": if (float.TryParse(value, inv, out f)) _gpuTempSize = f; break;
            case "gputempcor": _gpuTempColor = ParseColor(value, 255, 165, inv); break;

            case "cputempativo": _cpuTempOn = IsYes(value); break;
            case "cputempx": if (float.TryParse(value, inv, out f)) _cpuTempX = f; break;
            case "cputempy": if (float.TryParse(value, inv, out f)) _cpuTempY = f; break;
            case "cputempfmt": _cpuTempFmt = value; break;
            case "cputempfonte": _cpuTempFont = value; break;
            case "cputemptamanho": if (float.TryParse(value, inv, out f)) _cpuTempSize = f; break;
            case "cputempcor": _cpuTempColor = ParseColor(value, 255, 0, inv); break;

            case "psuestativo": _psuEstOn = IsYes(value); break;
            case "psuestx": if (float.TryParse(value, inv, out f)) _psuEstX = f; break;
            case "psuesty": if (float.TryParse(value, inv, out f)) _psuEstY = f; break;
            case "psuestfmt": _psuEstFmt = value; break;
        }
    }

    internal static void DrawExtended(Action<string, float, float, string, float, uint> drawStyled)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (_gpuPowerOn)
        {
            var txt = string.Format(inv, _gpuPowerFmt.Replace("{v:0.0}", "{0:0.0}").Replace("{v}", "{0}"), _gpuPowerW);
            drawStyled(txt, _gpuPowerX, _gpuPowerY, _gpuPowerFont, _gpuPowerSize, _gpuPowerColor);
        }
        if (_gpuTempOn)
        {
            var txt = string.Format(inv, _gpuTempFmt.Replace("{v}", "{0}"), _gpuTempC);
            drawStyled(txt, _gpuTempX, _gpuTempY, _gpuTempFont, _gpuTempSize, _gpuTempColor);
        }
        if (_cpuTempOn)
        {
            var txt = string.Format(inv, _cpuTempFmt.Replace("{v}", "{0}"), 0);
            drawStyled(txt, _cpuTempX, _cpuTempY, _cpuTempFont, _cpuTempSize, _cpuTempColor);
        }
        if (_psuEstOn)
        {
            var estW = _gpuPowerW > 0 ? _gpuPowerW + 65f : 0f;
            var txt = string.Format(inv, _psuEstFmt.Replace("{v:0.0}", "{0:0.0}").Replace("{v}", "{0}"), estW);
            drawStyled(txt, _psuEstX, _psuEstY, _fontName, _fontSize, _textColor);
        }
    }

internal static void SetExtendedValues(float gpuPowerW, int gpuTempC, int cpuTempC)
{
    _gpuPowerW = gpuPowerW;
    _gpuTempC = gpuTempC;
    _cpuTempC = cpuTempC;
}
}



