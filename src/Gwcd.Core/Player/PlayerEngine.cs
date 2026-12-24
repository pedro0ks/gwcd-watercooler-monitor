using Gwcd.Core.Animation;
using Gwcd.Core.Localization;
using Gwcd.Core.Protocol;
using Gwcd.Core.Usb;

namespace Gwcd.Core.Player;

public enum Wake
{
    Timeout,
    Reload,
    Stop,
}

/// <summary>Tudo o que o laÃ§o do player precisa do mundo externo (substituÃ­vel em teste).</summary>
public interface IPlayerHost
{
    long NowMs { get; }

    /// <summary>Textos no idioma atual (pode mudar quando a janela pede para recarregar).</summary>
    Texts Texts { get; }

    /// <summary>Espera atÃ© <paramref name="ms"/> ms ou atÃ© a janela pedir para recarregar/parar.</summary>
    Wake Wait(int ms);

    /// <summary>Pausa curta e nÃ£o interrompÃ­vel (usada na conexÃ£o com a tela).</summary>
    void Sleep(int ms);

    /// <summary>Abre a tela; null se nÃ£o estiver conectada. Pode lanÃ§ar IOException.</summary>
    IUsbPipe? OpenDevice();

    /// <summary>Abre a animaÃ§Ã£o escolhida; null se nenhuma. Pode lanÃ§ar IOException/InvalidDataException.</summary>
    LcdAnimationReader? OpenCurrentAnimation();

    ReadOnlySpan<byte> TransformFrame(ReadOnlySpan<byte> jpeg) => jpeg;

    void ReportStatus(PlayerStatus status);
}

public enum PlayerState
{
    Idle,
    NoDevice,
    Playing,
    Error,
}

public readonly record struct PlayerStatus(PlayerState State, string Message)
{
    public string Serialize() => $"{State}\n{Message}";

    public static PlayerStatus Parse(string text, Texts t)
    {
        var parts = text.Split('\n', 2);
        return Enum.TryParse<PlayerState>(parts[0].Trim(), out var s)
            ? new PlayerStatus(s, parts.Length > 1 ? parts[1].Trim() : "")
            : new PlayerStatus(PlayerState.Error, t.UnknownState);
    }
}

/// <summary>
/// LaÃ§o do player: manda o quadro atual, espera a duraÃ§Ã£o dele e repete. Reconecta sozinho
/// quando a tela some (cabo, suspensÃ£o do PC, outro programa) e troca de animaÃ§Ã£o quando a janela
/// avisa.
/// </summary>
public sealed class PlayerEngine(IPlayerHost host) : IDisposable
{
    public const int RetryDelayMs = 3000;

    /// <summary>
    /// A tela exibe sempre o quadro anterior ao Ãºltimo recebido, entÃ£o uma imagem parada precisa
    /// ser reenviada; uma vez por segundo tambÃ©m serve de "keep-alive".
    /// </summary>
    public const int StaticResendMs = 1000;

    /// <summary>Atraso tolerado antes de desistir de "alcanÃ§ar" o cronograma (ex.: volta da suspensÃ£o).</summary>
    public const int MaxLagMs = 1000;

    private const int IdleWaitMs = 60_000;

    private LcdDevice? _device;
    private LcdAnimationReader? _animation;
    private bool _animationLoaded;
    private int _frame;
    private long _nextDue;
    private PlayerStatus? _lastStatus;

    public void Run()
    {
        while (Step()) { }
    }

    /// <summary>Uma iteraÃ§Ã£o do laÃ§o. Retorna false quando foi pedido para parar.</summary>
    public bool Step()
    {
        if (!_animationLoaded)
            LoadAnimation();

        if (_animation is null)
            return Continue(host.Wait(IdleWaitMs));

        if (_device is null && !TryConnect())
            return Continue(host.Wait(RetryDelayMs));

        var frames = _animation.Index.Frames;
        try
        {
            _device!.SendFrame(host.TransformFrame(_animation.ReadFrame(_frame)));
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException)
        {
            // Arquivo corrompido: parar de tocar em vez de mandar lixo para a tela.
            CloseAnimation();
            Report(PlayerState.Error, host.Texts.AnimationDamaged);
            return Continue(host.Wait(IdleWaitMs));
        }
        catch (IOException e)
        {
            DropDevice();
            Report(PlayerState.NoDevice, DescribeDeviceError(e, host.Texts));
            return Continue(host.Wait(RetryDelayMs));
        }

        Report(PlayerState.Playing, host.Texts.Playing(_device.Size.ToString()));

        var delay = frames.Length == 1 ? StaticResendMs : Math.Max(frames[_frame].DelayMs, 100);
        _frame = (_frame + 1) % frames.Length;

        // Cronograma absoluto: o tempo gasto no USB nÃ£o acumula atraso na animaÃ§Ã£o.
        _nextDue += delay;
        var now = host.NowMs;
        if (now - _nextDue > MaxLagMs)
            _nextDue = now;
        return Continue(host.Wait((int)Math.Max(0, _nextDue - now)));
    }

    private bool Continue(Wake wake)
    {
        switch (wake)
        {
            case Wake.Stop:
                return false;
            case Wake.Reload:
                _animationLoaded = false;
                break;
        }
        return true;
    }

    private void LoadAnimation()
    {
        CloseAnimation();
        _animationLoaded = true;
        _frame = 0;
        _nextDue = host.NowMs;
        try
        {
            _animation = host.OpenCurrentAnimation();
            if (_animation is null)
                Report(PlayerState.Idle, host.Texts.NothingSelected);
        }
        catch (InvalidDataException)
        {
            Report(PlayerState.Error, host.Texts.AnimationDamaged);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Report(PlayerState.Error, host.Texts.AnimationOpenFailed);
        }
    }

    private bool TryConnect()
    {
        IUsbPipe? pipe;
        try
        {
            pipe = host.OpenDevice();
        }
        catch (IOException e)
        {
            Report(PlayerState.NoDevice, DescribeDeviceError(e, host.Texts));
            return false;
        }
        if (pipe is null)
        {
            Report(PlayerState.NoDevice, host.Texts.ScreenNotFound);
            return false;
        }

        try
        {
            _device = LcdDevice.Connect(pipe, host.Sleep);
        }
        catch (IOException e)
        {
            Report(PlayerState.NoDevice, DescribeDeviceError(e, host.Texts));
            return false;
        }
        _frame = 0;
        _nextDue = host.NowMs;
        return true;
    }

    /// <summary>
    /// Texto para o usuÃ¡rio: o que aconteceu e o que fazer, no idioma escolhido. Detalhes de
    /// protocolo nÃ£o ajudam quem lÃª.
    /// </summary>
    public static string DescribeDeviceError(IOException e, Texts t) => e switch
    {
        UsbTransferException usb => usb.Describe(t),
        LcdProtocolException => t.ScreenUnexpectedReply,
        _ => t.ScreenConnectionLost,
    };

    private void DropDevice()
    {
        _device?.Dispose();
        _device = null;
    }

    private void CloseAnimation()
    {
        _animation?.Dispose();
        _animation = null;
    }

    private void Report(PlayerState state, string message)
    {
        var status = new PlayerStatus(state, message);
        if (status == _lastStatus)
            return;
        _lastStatus = status;
        host.ReportStatus(status);
    }

    public void Dispose()
    {
        DropDevice();
        CloseAnimation();
    }
}


