namespace PokeNexus.Core;

// Single-process re-entrancy guard for emulator launches. TryEnter succeeds only
// for the first caller while a launch is in flight, so duplicate UI messages
// (key repeat, held gamepad button, rapid clicks) cannot spawn a second emulator.
// Held for the whole launch/session and released by Exit in a finally.
public sealed class LaunchGate
{
    private int _busy;

    public bool IsBusy => Volatile.Read(ref _busy) != 0;

    public bool TryEnter() => Interlocked.CompareExchange(ref _busy, 1, 0) == 0;

    public void Exit() => Interlocked.Exchange(ref _busy, 0);
}
