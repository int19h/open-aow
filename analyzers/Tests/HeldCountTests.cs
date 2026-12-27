using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Aow.Analyzers.Tests;

public sealed class HeldCountTests
{
    private const string Header = """
        using System;

        public class HeldLock : IDisposable
        {
            public void Dispose() { }
            public void KeepRaised() { }
        }

        public class Gate
        {
            private HeldLock? _held;
            private int _count;
            private byte _narrowCount;
            private int _position;
            private int _frameCount;

            public void Lock() => _count += 1;
            public void Unlock() => _count -= 1;
            public void LockIndirect() => RaiseCount();
            public void UnlockIndirect() => LowerCount();
            public void RaiseCount() => _count += 1;
            public void LowerCount() => _count -= 1;
            public void SynchronizeBegin() => _count++;
            public void SynchronizeEnd() => _count--;
            public void LockEvent() => _narrowCount = (byte)(_narrowCount + 1);
            public void UnlockEvent() => _narrowCount = (byte)(_narrowCount - 1);
            public IDisposable BeginUpdate() => throw new NotSupportedException();
            public void EndUpdate() { }
            public void Lock(int area) { }
            public void Unlock(int area) { }
            public HeldLock LockMap() => throw new NotSupportedException();
            public void LockArea() { }
            public void UnlockArea() { }
            public void Take(HeldLock held) { }
            public bool IsVisible => _position == 0;
            public void BeginFrame() { _position = 0; }
            public void EndFrame() { _frameCount += 1; }
            public void LockFrame() => _frameCount -= 1;
            public void UnlockFrame() { }
            public void Work() { }

            public sealed class SurfaceLock
            {
            }

            public SurfaceLock LockPixels() => throw new NotSupportedException();

            public void UnlockPixels() { }

        """;

    [Theory]
    [InlineData("_count += 1; Work(); _count -= 1;")]
    [InlineData("_count++; Work(); --_count;")]
    // A raise by hand and the method that lowers that field, and the other way round.
    [InlineData("_count += 1; Work(); Unlock();")]
    [InlineData("Lock(); Work(); _count -= 1;")]
    [InlineData("_narrowCount = (byte)(_narrowCount + 1); Work(); _narrowCount = (byte)(_narrowCount - 1);")]
    [InlineData("Lock(); Work(); Unlock();")]
    [InlineData("SynchronizeBegin(); Work(); SynchronizeEnd();")]
    [InlineData("LockEvent(); Work(); UnlockEvent();")]
    [InlineData("_ = BeginUpdate(); Work(); EndUpdate();")]
    [InlineData("Lock(); try { Work(); } catch { Unlock(); throw; }")]
    [InlineData("if (_position == 0) { Lock(); } Work(); if (_position == 0) { Unlock(); }")]
    [InlineData("Action run = () => { Lock(); Work(); Unlock(); };")]
    [InlineData("Run(); void Run() { Lock(); Work(); Unlock(); }")]
    // The try around a lambda ends before the lambda runs, so it covers no call in it.
    [InlineData("try { Action run = () => { Lock(); Work(); Unlock(); }; } finally { Work(); }")]
    [InlineData("try { Action run = () => { Lock(); Work(); Unlock(); }; } finally { Unlock(); }")]
    [InlineData("try { Work(); } catch { Action run = () => { try { Lock(); Work(); Unlock(); } catch { Work(); } }; }")]
    // The step before the try leaves the count raised.
    [InlineData("Lock(); Work(); try { Work(); } finally { Unlock(); }")]
    [InlineData("Lock(); object step = new(); try { Work(); } finally { Unlock(); }")]
    [InlineData("if (_position == 0) { Lock(); Work(); } try { Work(); } finally { Unlock(); }")]
    // Each raise has its own lower.
    [InlineData("Lock(); Work(); Unlock(); Lock(); try { Work(); } finally { Unlock(); }")]
    [InlineData("Lock(); try { Work(); } finally { Unlock(); } Lock(); Work(); Unlock();")]
    // The finally block of another count does not help, and a call in it can throw too.
    [InlineData("Lock(); try { Work(); } finally { UnlockArea(); } Unlock();")]
    [InlineData("Lock(); try { } finally { Work(); } Unlock();")]
    [InlineData("while (_position == 0) { Lock(); Work(); Unlock(); }")]
    // One way out keeps the count, and the other one lowers it after a call.
    [InlineData("Lock(); if (_position == 0) { return; } Work(); Unlock();")]
    // The Dispose of a holder is a lower.
    [InlineData("IDisposable held = BeginUpdate(); Work(); held.Dispose();")]
    [InlineData("HeldLock? held = _position == 0 ? LockMap() : null; Work(); held?.Dispose();")]
    [InlineData("HeldLock held; held = LockMap(); Work(); held.Dispose();")]
    public async Task ACountThatAThrowLeavesRaisedIsReported(string body)
    {
        Diagnostic diagnostic = Assert.Single(await CheckAsync(body));
        Assert.Equal(HeldCountAnalyzer.DiagnosticId, diagnostic.Id);
        Assert.Contains("lowers in the same method", diagnostic.GetMessage(), comparisonType: StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("_ = BeginUpdate(); Work();")]
    [InlineData("LockMap(); Work();")]
    [InlineData("_ = LockMap();")]
    [InlineData("HeldLock held = LockMap(); Work();")]
    [InlineData("HeldLock? held = LockMap(); if (held is not null) { Work(); }")]
    [InlineData("_ = new HeldLock();")]
    [InlineData("Action run = () => LockMap();")]
    // The lower of the lambda is no lower of the method.
    [InlineData("_ = BeginUpdate(); Action run = () => EndUpdate();")]
    public async Task AHolderThatNothingKeepsIsReported(string body)
    {
        Diagnostic diagnostic = Assert.Single(await CheckAsync(body));
        Assert.Equal(HeldCountAnalyzer.DiagnosticId, diagnostic.Id);
        Assert.Contains("nothing keeps it", diagnostic.GetMessage(), comparisonType: StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("_count += 1; try { Work(); } finally { _count -= 1; }")]
    [InlineData("Lock(); try { Work(); } finally { Unlock(); }")]
    // The finally block lowers the count that the hand change and the paired method share.
    [InlineData("_count += 1; try { Work(); } finally { Unlock(); }")]
    [InlineData("Lock(); try { Work(); } finally { _count -= 1; }")]
    [InlineData("using (BeginUpdate()) { Work(); }")]
    // Another method gives the count back.
    [InlineData("Lock(); Work();")]
    // The count goes down first, so nothing between the two holds it.
    [InlineData("Unlock(); Work(); Lock();")]
    // A count of the method alone ends with the method.
    [InlineData("int depth = 0; depth += 1; Work(); depth -= 1;")]
    // One run takes one of the two branches.
    [InlineData("if (_position == 0) { _count += 1; } else { Work(); _count -= 1; }")]
    [InlineData("switch (_position) { case 0: _count += 1; break; default: _count -= 1; break; }")]
    // A position is no count.
    [InlineData("_position++; Work(); _position--;")]
    // A lock with arguments, such as the lock of a surface, is no count.
    [InlineData("Lock(1); Work(); Unlock(1);")]
    // Surface.Lock returns the pixel description and raises no count. The ref argument moved into that result (issue 327).
    [InlineData("LockPixels(); Work(); UnlockPixels();")]
    // The lambda runs later, as the release of a holder does.
    [InlineData("Lock(); Action release = () => Unlock();")]
    // The way that raises the count leaves before the lower.
    [InlineData("if (_position == 0) { Lock(); return; } Work(); Unlock();")]
    [InlineData("while (_position == 0) { if (_count == 0) { Lock(); break; } Work(); } Work();")]
    // Nothing between the raise and the try can throw.
    [InlineData("Lock(); bool isDone = false; try { Work(); isDone = true; } finally { if (isDone) { Unlock(); } }")]
    [InlineData("Lock(); LockArea(); try { Work(); } finally { UnlockArea(); Unlock(); }")]
    [InlineData("if (_position == 0) { Lock(); } try { Work(); } finally { if (_position == 0) { Unlock(); } }")]
    // A raise in one branch of an if, with a lower in a later finally, is a limit.
    [InlineData("if (_position == 0) { Lock(); } try { Work(); } finally { Unlock(); }")]
    // The inputs of the review. A complete pair, a branch that leaves, and a lower under its own condition.
    [InlineData("bool isFast = _position == 0; if (isFast) { Lock(); try { Work(); } finally { Unlock(); } } Lock(); try { Work(); } finally { Unlock(); }")]
    [InlineData("bool isFast = _position == 0; if (isFast) { Lock(); try { Work(); } finally { Unlock(); } return; } Lock(); try { Work(); } finally { Unlock(); }")]
    [InlineData("bool isFast = _position == 0; Gate a = new(); Gate b = new(); if (isFast) { a.Lock(); try { Work(); } finally { a.Unlock(); } } b.Lock(); try { Work(); } finally { b.Unlock(); }")]
    [InlineData("bool isFast = _position == 0; Lock(); try { if (isFast) { Lock(); try { Work(); } finally { Unlock(); } } } finally { Unlock(); }")]
    [InlineData("Gate[] gates = new Gate[0]; foreach (Gate g in gates) { if (g.IsVisible) { g.Lock(); try { Work(); } finally { g.Unlock(); } } } Lock(); try { Work(); } finally { Unlock(); }")]
    [InlineData("bool isReady = _position == 0; if (isReady) { Lock(); } else { return; } try { Work(); } finally { Unlock(); }")]
    [InlineData("bool isReady = _position == 0; if (isReady) { Lock(); } else { throw new InvalidOperationException(); } try { Work(); } finally { Unlock(); }")]
    [InlineData("Gate[] gates = new Gate[0]; foreach (Gate g in gates) { if (g.IsVisible) { g.Lock(); } else { continue; } try { Work(); } finally { g.Unlock(); } }")]
    [InlineData("bool isFast = _position == 0; if (isFast) { Lock(); return; } Lock(); try { Work(); } finally { Unlock(); }")]
    [InlineData("bool isFast = _position == 0; Gate a = new(); Gate? held = null; if (isFast) { held = a; held.Lock(); } try { Work(); } finally { held?.Unlock(); }")]
    [InlineData("int mode = _position; if (mode == 0) { Lock(); } try { Work(); } finally { switch (mode) { case 0: Unlock(); break; } }")]
    [InlineData("bool isFast = _position == 0; int start = _count; if (isFast) { Lock(); } try { Work(); } finally { while (_count > start) { Unlock(); } }")]
    // EndFrame raises the field, and LockFrame lowers it, so neither pairs across that step.
    [InlineData("_frameCount += 1; Work(); EndFrame();")]
    [InlineData("LockFrame(); Work(); _frameCount -= 1;")]
    // A paired method that reaches the count only through another call is not tied to the field.
    [InlineData("LockIndirect(); Work(); _count -= 1;")]
    [InlineData("_count += 1; Work(); UnlockIndirect();")]
    [InlineData("try { Lock(); Work(); } finally { Unlock(); }")]
    [InlineData("Lock(); try { try { Work(); } catch { Work(); } } finally { Unlock(); }")]
    [InlineData("Lock(); Unlock();")]
    [InlineData("try { Action run = () => { Lock(); try { Work(); } finally { Unlock(); } }; } finally { Work(); }")]
    [InlineData("_ = BeginUpdate(); try { Work(); } finally { EndUpdate(); }")]
    // A loop that reads a text goes up at one word and down at another one.
    [InlineData("while (true) { switch (_position) { case 0: _count += 1; break; default: _count -= 1; break; } Work(); }")]
    // The holder has an owner.
    [InlineData("using HeldLock held = LockMap(); Work();")]
    [InlineData("using HeldLock? held = _position == 0 ? LockMap() : null; Work();")]
    [InlineData("HeldLock held = LockMap(); using (held) { Work(); }")]
    [InlineData("HeldLock held = LockMap(); try { Work(); } finally { held.Dispose(); }")]
    [InlineData("HeldLock held = LockMap(); Action release = () => held.Dispose(); Work();")]
    [InlineData("_held = LockMap(); Work();")]
    [InlineData("Take(LockMap()); Work();")]
    [InlineData("LockMap().KeepRaised(); Work();")]
    [InlineData("Func<HeldLock> run = () => LockMap(); Work();")]
    public async Task ACountThatIsHeldOrNotPairedPasses(string body) => Assert.Empty(await CheckAsync(body));

    private static async Task<ImmutableArray<Diagnostic>> CheckAsync(string body)
        => await Harness.DiagnosticsAsync($"{Header}    public void Check() {{ {body} }}\n}}\n", analyzer: new HeldCountAnalyzer());
}
