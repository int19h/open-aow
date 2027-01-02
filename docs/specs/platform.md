# Platform specification

State: draft, 2026-10-25. Covers the host that runs the transpiled game: process startup and the
main form's role, the window and the presenter's SDL side, input mapping, the clock, audio (music
and sound effects), the intro video, files and paths, settings in place of the registry, message
boxes, the `Application` stub, the networking transport hook, plug-ins, and the headless host.
The graphics contract the host fulfils is `graphics.md` sections 7 and 8; the loaded UI it feeds
input to is `ui-layout.md`; the RTL services it implements are `rtl-shim.md`'s `IRtlHost`. Facts
come from `src/delphi3` of the `aow` recovery repository and the original GOG install
as read on 2026-10-25. Section 7 gained the replacement primitive and the file log of milestone
9.7 on 2026-11-06 (brief 9.7-4).

## 1. Decisions

1. SDL3 through a thin binding, one window, one thread. The original runs everything on the main
   thread in a synchronous frame loop (`graphics.md` 7.2), and the host keeps that: SDL events are
   pumped where the original called `Application.ProcessMessages`, audio mixing is the only other
   thread and it never touches game state.
2. The game root is the directory of an installed game (GOG, Steam or the CD), or an installer or a zip of it
   that the player picks and the port unpacks. Section 7 says how a start finds it. The port never writes into it: a user data directory overlays it for saves, user
   lists, e-mail folders and logs (section 7). File names are resolved case-insensitively with
   either separator, because the source spells the same directories three ways.
3. Audio is rewritten behind the original's own abstraction. `Sound.pas` already defines an
   abstract `TSoundSystem` with one backend, `GalSndS.pas` over `Galaxy.dll`; the port supplies a
   second backend, `SdlSoundSystem` (Delphi `TSdlSoundSystem`), that mixes WAV samples in C# and plays the Impulse Tracker
   songs through libopenmpt, with the Galaxy backend's volume, panning, fade and loop semantics
   (section 5).
4. The intro film plays on every platform without a native library. `INTRO.AVI` is Indeo Video 3.2
   (`IV32`), and the port decodes it with its own C# code (section 6). A missing or unreadable file
   goes on to the title scene. Nothing else in the game is video.
5. Settings replace the registry one to one: the 40 values `GameSettings` (Delphi `TAoWRegistry`) reads and writes under
   `\Software\Triumph Studios\Age of Wonders\<Section>` become entries of a settings file in the
   user data directory, keyed `Section/Name`, read and written through the shim's `Registry` (Delphi `TRegistry`)
   (`rtl-shim.md`). File associations and the DirectPlay lobby registration are no-ops.
6. The CD check and the single-instance mapping go. `CanStartGame` returns `True`; the memory check
   with it is meaningless today. The `dplobby` command line start is ignored until networking
   exists.

## 2. Startup and the main form

`AoW.dpr` (`ui-layout.md` 4.1) is transcribed as `Program.Main`: set the title, create the 77 data
modules in order, create the main form, run. `MainForm` (Delphi `TMainForm`) is the host object. It
owns the UI context (`MainForm.UI`) that holds the 77 modules (issue 196), creates it before the
modules load and disposes it last on exit. It also owns the one game engine (issue 224): after the
startup units run, `Startup.CreateEngine` creates the engine, subscribes the map-load handlers of
`City`, `BehaviorAG`, `MainAG` and `IndependentAG` and registers the game's classes, the order in
which the Delphi units did it after `AoWE` created the engine. The context carries the engine, so
the modules and the form reach it as `UI.Engine`. The headless host and the tools create the engine
the same way and pass it on. The engine objects reach it through their owners or their holder
(`design.md` section 9), so no engine global remains. Its handlers are transcribed, with the Windows parts replaced:

| handler | what it does | host replacement |
|---|---|---|
| `FormCreate` | `RegisterTacticalCombat`; client size 640 by 480; registers the lobby server; loads `RELEASE\RELEASE.HSS` (the scenario set); debug window when debug mode; `DXDC.UseVideoMemory` from detail level; window state and position from settings; sound settings from the registry (section 5.1); `DD.SetCooperativeLevel`; `InitializeSoundSystem('Galaxy', ...)` when sound quality is not 0, then music and Sfx volume; video size and mode from settings, full screen when the mode says so; `General.Manager` size from the back surface; multiplayer names from settings; `RestoreWindowLayout`; `SetCurrentDir(StartupDirectory)`; combat font | the lobby registration, `DXDC`, `WinDC` and `DD` lines fall away or address `SdlDisplayController` (Delphi `TSdlDC`) and the fullscreen flag; `InitializeSoundSystem('SDL', ...)`; the debug window becomes a log |
| `FormShow` | `ParamStr(1)`: `dplobby` starts the lobby, an existing `.asg` or `.acg` queues `DeferredSetupAction := 2` behind the title scene, else splash (demo), intro (`IntroScene.Execute`) unless debug or `Skip Intro`, else the title scene | the same for the intro and the title scene. A start with a file opens it as section 3.2 says, without the intro |
| `DisplayUpdateFrame` | the frame procedure (`graphics.md` 7.2) | transcribed |
| `DisplayMouseDown`, `DisplayMouseMove`, `DisplayMouseUp`, `DisplayDblClick`, `DisplayKeyDown`, `DisplayKeyPress` | forward to `General.Manager` (`CheckMouseDown` and the others) with modal checks | called by the event pump (section 3) |
| `DisplayResizeBackSurface`, `DisplaySurfaceDataLost`, `DisplayActivateDC`, `DisplaySwapDC` | manager size and layout reset, video mode bookkeeping | transcribed against `SdlDisplayController` |
| `FormCloseQuery` | asks the map to exit (`ExitGame(egmTerminate)`), refuses while in combat with a confirm dialog | the window close event asks the same question |
| `FormDestroy` | releases sound, saves the layout and every setting | the same on exit, except a run forced by `--fullscreen` or `--windowed` writes neither the mode nor the size unless the player chose a mode (section 8). The way to the background writes the same settings (section 8) |

Both game hosts create their `ILoggerFactory` immediately after the process safety setup, before the
culture check and every game startup step. `GlobalExceptionHandlers` then logs
unhandled exceptions and unobserved task exceptions to the console and the current run's file. The
`IRtlHost.LoggerFactory` slot travels with the other host services. Tests replace its resolution for
one asynchronous flow with `RtlHost.IsolateLoggerFactory`, which uses `AsyncLocal` and restores the
previous override on disposal.

The coded factory uses the Microsoft console provider and the port's small file provider. Options
come from code, not an `IConfiguration` binder. The console package carries
`Microsoft.Extensions.Configuration.Binder`, which stays unused. Console entries start at
Information. The file also keeps Debug entries, including the engine debug channel and hot AI loop
fallbacks. The publish check uses a self-contained deployment, not Native AOT or trimming.

`AoWEngine.StartupDirectory` defaults to `ExtractFilePath(Application.ExeName)` (`Engine.pas:8768`)
and the registry's `Startup Directory` can override it. `Root Directory` is a second registry path
that nothing in the original or the port reads. In the port `Application.ExeName` reports
`<game root>\AoW.exe`, so the startup directory defaults to the game root without touching the
transpiled code, and the setting stays writable for a user who keeps data elsewhere.

## 3. Window, presenter and input

The window is created at the minimum image times the fitted scale (`graphics.md` 7.4), with the
title from `Application.Title`, resizable, and with `SDL_WINDOW_HIGH_PIXEL_DENSITY` on so that the
scale counts real pixels. The desktop minimum is 640 by 480, and phones and tablets share 640 by
320. A resize changes the game's resolution and fits the preferred scale to the output, restoring
that scale when room returns. `IDisplayHost` (`graphics.md` section 8) is implemented over an
`SDL_Renderer` with a streaming XRGB8888 texture, expanded from the 555 frame. `Present` uploads
and draws. `ClientSize` reports the window's size in pixels divided by the fitted scale when
windowed, and the image size in full screen. Full-screen picture sizes come from the renderer's
real output, not the desktop panel. A pixel-size event after a mode change fits that output again.
Each mode or size change logs the desktop, window points and pixels, picture and scale.
`PointerPosition` maps the pointer through the scale and the margin around the image, a margin point
to the nearest edge pixel (`graphics.md` 7.4). `HasFocus` is the keyboard focus flag.
`ShowSystemCursor` toggles `SDL_ShowCursor`.

On iOS `SdlDisplayHost.SystemWindow` holds the one `ISystemWindow`. Its `FillsScreen` supplies the
read-only state of the dialog through `FullscreenForDialog`, and its `ScreenPixels` supplies the
live desktop through a turn. `IDisplayHost.Fullscreen` stays false there, so desktop full-screen
sizing never runs. Assigning the interface calls `SetSmallest` with the preferred minimum capped
to the screen. A later desired-scale change calls it before output fitting. The system can answer
with a larger window immediately, later or not at all. The running scale follows the output in each
case, and an open dialog keeps an unapplied scale row while marking the fitted scale Current.

The application id is `org.int19h.OpenAoW`. The macOS bundle identifier, the Linux desktop
file name, `StartupWMClass` and `SDL_APP_ID` all use that id. The host calls `SDL_SetAppMetadata`
and sets `SDL_APP_ID` before `SDL_Init`. The window is created hidden, the host sets the icon
from the embedded PNG, and then the host shows the window. A driver that declines the icon logs
the fact and continues. The headless host (section 10) creates no window and is unaffected.

Window tests that open an SDL window run that work in their own process. The process entry point
runs on the process main thread. SDL 3.5.0 `Cocoa_CreateDevice` returns null off that thread, and
`SDL_Init` then reports that no video device is available. xUnit 2.9 runs test methods on worker
threads, and the test host keeps its own main thread inside the runner. The same process is used
on Windows, Linux and macOS. A machine with no display skips these tests, and the skip reason
names the missing display. A set `DISPLAY` or `WAYLAND_DISPLAY` counts as a configured display,
and a configured display that fails is a failure the run shows. A display that is present and
whose video init fails is a test failure. The failure names SDL's error, the platform and whether
the caller is the process main thread.

Every window test runs through that child process. The build installs a guard in every test project
whose resolved reference closure contains `Aow.Platform`, including a reference that arrives through
another project. A project whose name ends in `.Tests` gets `IsTestProject` from
`Directory.Build.props`, and a final value that is not true fails the build. The guard runs when
`SdlDisplayHost` starts SDL video and when `SdlWindowTestHost` initializes video for the child. It
passes only on the thread that ran the child process entry point. The child records that thread
from `Main` when the entry assembly is the test assembly. An environment variable does not pass the
guard. The same guard refuses `SdlAudioOutput` in every test process, the child included, so a test
does not open an audio device. The hook accepts one install and refuses a clear or a second
install. A test call to `SDL_Init`, `SDL_InitSubSystem`, `SDL_VideoInit`, `SDL_AudioInit`,
`SDL_CreateWindow`, `SDL_CreateWindowWithProperties`, `SDL_CreatePopupWindow`,
`SDL_CreateWindowAndRenderer`, `SDL_CreateRenderer`, `SDL_CreateRendererWithProperties`,
`SDL_CreateGPURenderer`, `SDL_ShowMessageBox`, `SDL_ShowSimpleMessageBox`, `SDL_OpenAudioDevice`,
`SDL_OpenAudioDeviceStream`, `SDL_LoadObject`, `SDL_LoadFunction` or `SDL_UnloadObject` on
SDL.SDL3 in the assembly SDL3-CS is a build error outside the type
`Aow.Game.Tests.SdlWindowTestHost` in the assembly `Aow.Game.Tests`. A window-test attribute does not allow a call.

In test code outside SdlWindowTestHost, every authored DllImport and every authored LibraryImport on any declaration (methods, local functions, operators, conversion operators, and any other member) is refused unless its library and its entry point are in the allow set. The entry point is the EntryPoint argument, or else the declared method symbol name. A DllImport whose ExactSpelling is not true also matches the A and W forms of an allow-set entry. A LibraryImport matches the exact entry point. The allow set is GetCurrentThreadId and SetErrorMode on kernel32.dll, gettid and getpid and pthread_main_np on libc, GetSystemMetrics on user32.dll, and CGGetOnlineDisplayList on /System/Library/Frameworks/CoreGraphics.framework/CoreGraphics. An entry that differs in any way, including a leading underscore, an ordinal, or another library spelling, is outside the set and is refused. That underscore refusal closes the macOS binder spelling with no Mac run. A library whose text contains SDL is refused in every test, including inside SdlWindowTestHost. A ComImport attribute in System.Runtime.InteropServices on any type declaration is refused outside SdlWindowTestHost. A call to any NativeLibrary member, a call or a method reference to Marshal.GetDelegateForFunctionPointer or Marshal.GetFunctionPointerForDelegate, an invocation of an unmanaged function pointer, and an override or a call of AssemblyLoadContext.LoadUnmanagedDll or a call of LoadUnmanagedDllFromPath, are refused outside SdlWindowTestHost. Those three framework names match every carrier of that metadata name in the compilation and its reference set, so an ambiguous metadata name refuses a call on any carrier. The accepted limits are code a source generator emits, an authored file under a generated name (.g.cs, .generated.cs, .designer.cs, or an auto-generated header), an UnsafeAccessor onto a binding entry, reflection, dynamic code (Reflection.Emit, compiled expressions, a dynamically loaded assembly), and a native file renamed so that its name lacks SDL (or planted under an allow-set library name).

A managed function pointer is allowed. A library or entry name that is not a compile-time constant is not a separate limit. Every attribute argument is a compile-time constant.

A failure names
the test. When no test method is on the stack, it names the thread,
whether that thread is the process main thread, and the process id. On Windows the parent has not
recorded a main thread, and that sentence says the main thread is not known. The message says to
use `[SdlWindowFact]`. The game leaves the hook unset. A game run pays one null check at each window
and one at each audio output.

`--fullscreen` forces full screen for that run and `--windowed` forces a window. With neither
flag the saved `Display Mode` decides (section 8). The two flags together are refused. The
process prints the usage text and exits with code 1. `--scale` likewise overrides `Video/Scale`
for one run. Without a stored scale the desktop starts at 1 and a phone or tablet starts at its
screen density. Applying the video dialog stores scale and mode. Alt+Enter stores only the mode.

`--min-size WIDTHxHEIGHT` sets the minimum image, and `--target-device NAME` sets the defaults of
`--min-size`, `--scale` and the display mode from the table in `TargetDevice.All` (issue 663). An
explicit switch wins over the device. `--min-size` takes 320x200 to 16384x16384. The scale and
mode of a device count as forced for that run. An unknown name or a malformed size prints the
reason and the usage text, and the process exits with code 1.

`Present` waits for the vertical blank (`SDL_SetRenderVSync` with interval 1), so a scrolled frame
never tears. The game's limiter (`graphics.md` 7.2) keeps its 33 ms target, which is two refreshes
at 60 Hz. The port's own setting `Video/VSync` (section 8) turns the wait off at 0, and
`--no-vsync` does the same for one run. A driver without vsync logs the fact and presents without it.
The headless host (section 10) has no renderer and is unaffected.

`PumpEvents` is `Application.ProcessMessages`: it drains the SDL queue and translates:

| SDL event | delivered as |
|---|---|
| mouse button down | `DisplayMouseDown(Sender, Button, Shift, X, Y)` with `mbLeft` or `mbRight` (the game tests both, 32 sites each; the middle button is ignored as the original ignored it), `Shift` with `ssLeft` or `ssRight` plus `ssShift`, `ssCtrl`, `ssAlt` from the modifier state, and `ssDouble` on the second press of a double click. A double click is a second press of the same button within the system double-click time (500 ms) and 4 pixels of the first; the VCL then sent `DblClick` before the second `MouseDown`, so the host calls `DisplayDblClick` and then `DisplayMouseDown` with `ssDouble` |
| mouse button up | `DisplayMouseUp` with the same conventions |
| mouse motion | `DisplayMouseMove(Sender, Shift, X, Y)`; when the pointer leaves the image, one `MouseMove([], -1, -1)` as the display control did |
| mouse wheel, two fingers on a trackpad | `Pan(x, y)` on `IDisplayEvents` when the gesture starts over the map, see "The wheel and the trackpad" below. Elsewhere `MouseWheel(steps, shift, x, y)` at the pointer mapped through the viewport. Positive steps is a roll away from the user. The mark for a flipped wheel is not read, see below. Fractional y accumulates until it reaches a whole step. A roll whose sign differs from the remainder clears the remainder first. A point outside the output is ignored and does not add to the remainder. This is a port addition the original does not have. `HeadlessDisplayHost.Wheel` uses the same code. Section 7 of `ui-layout.md` says where the wheel goes |
| key down | `DisplayKeyDown(Sender, Key, Shift)` with a Windows virtual key code. The game tests `VK_ESCAPE` (23 sites), the arrows, `VK_SPACE`, `VK_RETURN`, `VK_DELETE`, `VK_PRIOR`, `VK_NEXT` and `VK_F1`, `F3` to `F8`, `F11`, `F12`, and compares letter keys against `Ord('A')` style constants, so the mapping covers the full virtual key set: letters and digits from the SDL keycode (upper-cased ASCII), the rest from a table of SDL scancodes to `VK_*` values. Key repeat is delivered as the original received `WM_KEYDOWN` repeats |
| text input | `DisplayKeyPress(Sender, Key)` with the character converted from UTF-8 to code page 1252; a character outside the code page is dropped. The control characters the VCL delivered through `WM_CHAR` are synthesized from key down: `#13` for Return, `#8` for Backspace, `#27` for Escape, `#9` for Tab |
| window resize, focus gained or lost, close requested | `CustomDisplay.Resize` (Delphi `TCustomDisplay`), `Application.Active`, `FormCloseQuery` |
| the application is in the background, the system ends the application | `SdlDisplayHost.Suspending`, which writes the settings (section 8). SDL does not queue these events. It calls an event watch while the system waits, and a phone can stop the process before the next pump |

`ScrollMap` scrolls when the pointer is at the window edge and `Application.Active`; the host's
focus flag is that value. Text input is enabled while the window has focus.

The wheel and the trackpad. This is a port addition (issue 814). SDL sends one kind of event for the
wheel of a mouse and for two fingers on a trackpad, with fractions on both axes. `WheelScroll` decides
at the start of a gesture who takes it, with the question that a finger asks (`DragAt`):

| place where the gesture starts | effect |
|---|---|
| the world map or a battle | both axes move the map, through `Pan`, with its limits: no movement under a dialog, steps of two pixels, no scroll past the edge |
| the pages of a book | the horizontal axis turns a page, see below. The vertical axis rolls the wheel there, for a wheel and for a trackpad |
| a list, a text, a slider | the vertical axis rolls the wheel there (`InputMapper.Wheel`), and the horizontal axis does nothing |
| the small map, a button, any other panel | nothing |
| anywhere, while a button is held | a list under the pointer scrolls, and the map stays still |
| outside of the output | nothing |

The gesture stays with its first place while the pointer moves. It ends after 300 ms without an event.
SDL reports no start and no end. A lost focus and a held button end it too. When its window closes, or
another window covers the place, the events that follow do nothing, because they are mostly those that
a trackpad sends after the fingers left. This lasts until a pause of 300 ms, or one second at most, and
then the place is asked again. Another map, battle, day or player at the screen asks again at once
(`WatchPlace`).

The time of each event counts, and not the time of the pump, so a slow frame changes no gesture. An event
without a time gets the present one in `PumpEvents`. The source of the time, from SDL at ea7a2da:

| driver | wheel | button, finger and pen |
|---|---|---|
| `cocoa`, `wayland`, `windows`, `kmsdrm` | the event of the system, moved to the clock of SDL | the same |
| `uikit` | the moment when `GCMouse` calls, on a thread of its own | the event of the system |
| `android` | none. `SDL_PushEvent` adds the present time, on the thread of the Java part, which the game does not hold up | the same |
| `x11` | a scroll has the milliseconds of the X server where SDL means nanoseconds, and `WheelUnit.Milliseconds` reads them so. A wheel that X11 sends as a button has the moment of the pump | the moment of the pump |

The counter of the X server has 32 bits and starts again after 49 days. A time that goes back by more than
300 ms ends the gesture. The moment of the pump loses the way between two events that wait for the same slow
frame. So on X11 two clicks or taps at one place in such a frame are a double click, and a hold that starts
and ends in it is a tap. SDL passes no better time on. A pinch reads no time.

With Shift the whole turn moves the map sideways, and a turn toward the user shows what is to the
right. macOS turns the axis for Shift itself, and that turn is not turned back. A tilted wheel moves
the map sideways on every system.

The direction is the one that the player set in the system, for the map, a list and a page alike. With
natural scrolling the content goes with the fingers. The numbers of SDL already have that direction on
every system: macOS, Windows, X11 and Wayland turn them before SDL reads them, and SDL turns those of
`GCMouse` on iOS itself. `SDL_MOUSEWHEEL_FLIPPED` says only that natural scrolling is on, so the host
does not read it. Before issue 814 the host turned y back for it, and lists went against the fingers on
macOS, iOS and Wayland. SDL does not mark the events of X11 and Windows.

An event does not say which device it is from, so its numbers tell. A fraction that no wheel gives makes
the whole gesture one of a trackpad. A trackpad moves the map by the way of the fingers in points, times
the output pixels of a point, divided by the scale of the image. A notch of a wheel moves it by 96
pixels of the image (`WheelUnit.NotchDistance`), three hexes. A whole number can be of both. So the map
goes no farther than the fingers until the device is clear: after the second number of a wheel in a
gesture, or at the first one when the gesture before was of a wheel. A wrong guess makes a wheel slow for
one event and the map does not jump. `WheelUnit.Find` has the points for each video driver, from the
source of SDL at ea7a2da, the revision of the package:

| driver | one unit of a trackpad | one notch of a wheel | points | numbers of a wheel |
|---|---|---|---|---|
| `cocoa` | 10 points (`scrollingDelta` times 0.1) | whole lines, one or more with acceleration | 10 | whole |
| `uikit` | the number of `GCMouse`, whose unit Apple does not name | the same number | 10 | none, every event counts as a trackpad |
| `wayland` | 10 points (`WAYLAND_WHEEL_AXIS_UNIT`) | 1 | 10 | whole, and eighths that are no half |
| `x11` | the scroll increment that the driver of the device names. It is 10 points with Xwayland and 15 with libinput, and SDL does not pass it on, so the smaller one counts | 1 | 10 | whole, and eighths that are no half |
| `windows` | `WHEEL_DELTA`, for which a program scrolls three lines, about 100 points | 1 | 100 | whole |
| `android` | `AXIS_VSCROLL`, 64 points for the views of Android | 1 | 64 | whole |
| any other, with a line in the log | not known | not known | 10 | whole |

A wheel with fine steps sends parts of a notch. On Windows they count as fingers, and a notch makes 100
points, which is about the same way. On Wayland and X11 such a wheel gives eighths. Fingers go by whole
points or by any fraction, and they give an eighth that is no half about once in 300 events. So two of
them in a gesture without another fraction are a wheel, with its speed. A wheel with other parts of a
notch is slow there: 10 points for a notch. On macOS the system turns the fine steps into points itself.

`Pan` adds to two numbers and draws nothing, so all events of a pump cost one drawing of the map.

A pinch on a trackpad magnifies the picture about the pointer, as two fingers on the glass do about
their midpoint (`ScreenView`), up to four times. A pinch the other way goes back to the whole picture,
and a picture below 1.08 at the end of a pinch shows whole. While the picture is magnified, two fingers
over the map move the picture first, and the map takes the way that is left at the end of the picture.
A held button or a finger on the glass stops the pinch. A picture that is then below 1.08 shows whole
when the finger lifts, and at a lost focus.

| system | events of SDL at ea7a2da | scale of an event |
|---|---|---|
| macOS | `SDL_EVENT_PINCH_*` without a window and a place | the change since the last event |
| X11, Wayland | `SDL_EVENT_PINCH_*` without a place | the size since the start of the pinch, against the comment in the header of SDL. `TrackpadPinch` makes steps of it |
| Android | `SDL_EVENT_PINCH_*` of the points of a touch, which come as fingers too | not read while the fingers are down, or the picture grows twice |
| Windows | none. Windows gives a pinch to a program without touch input as Ctrl with the wheel, and the game reads that as a wheel | |
| iOS | the recognizer of SDL stops the game for a trackpad (issue 813). The part of iOS calls `SdlDisplayHost.Magnify` and `EndMagnify` | the step that the caller gives |

The pages of a book. A scroll to the side with a trackpad, a tilted wheel, Shift with the wheel and a
swipe of a finger to the side turn a page (`TurnPage`), after 40 pixels of the image
(`PageScroll.PageDistance`). The page goes with the fingers, so a swipe to the left shows the next one.
This holds for each window with buttons for its pages (`Window.PageBack`, `Window.PageForward`): the
spell book and the briefing of a campaign. The third book, the transfer between two scenarios of a
campaign, has one page. `TurnPage` calls the handler of the button, so at the first and the last page
nothing happens and no sound plays. While the page before it still turns, the next one ends that
animation, as a click does.

- One gesture turns one page. A trackpad sends events after the fingers left it, and they get weaker.
  They belong to the gesture, which ends by the rule above. A new swipe in the middle of them has no
  mark. It counts after the way in 50 ms was below a third of its highest value for 200 ms, and when it
  is at least three quarters of that value again (`PageScroll`). So one swipe never turns two pages, and
  the price is this: a second swipe that is gentler than the first is lost while the events of the
  first go on.
- The longer axis counts. A way up or down goes to the book as the wheel always did: a text scrolls,
  and where there is no text a whole step turns a page, while the animation holds back the ones that
  come during it. The scroll bar of a text keeps every movement.
- A finger decides when it leaves the place of its press. To the side it turns the page, also from a
  spell or a bookmark, and presses nothing. Up or down it scrolls or drags as before. A finger that
  starts to the side and then goes twice as far up or down, before a page turned, does that too, from
  the place of its press. A tap and a hold stay as they are.

Pen input. SDL 3.5.0 sends both pen events and a companion finger contact for an Apple Pencil. The
host takes the contact from the finger stream and hover from the pen stream. Pen contact on Windows,
Linux and Android keeps its existing mouse or touch behavior. Hover shows the game cursor where SDL
reports it. Pen side buttons keep their existing behavior. Pressure, tilt and rotation are ignored.
State-free pen-generated mouse motion is dropped because the pen event already carries it.

| Apple Pencil input | game input |
|---|---|
| squeeze began | right button down at the hover place, else at the last tip place |
| squeeze changed | no event |
| a new squeeze during a held squeeze | release the old button, then press at the new place |
| squeeze ended or cancelled | right button up at the stored press place |
| double tap | one right button down and up at the same chosen place |
| double tap during a squeeze | release the squeeze without another click |
| hover motion | mouse motion and the game cursor, without edge scrolling |
| proximity out or focus lost | end hover and release the squeeze button |

A squeeze or double tap before any touch or hover does nothing. The system setting `Ignore` turns its
action off. Every other setting gives the right button. Another source holding the right button blocks
both actions. During a squeeze, mouse motion and presses preserve that button. Every right-button
source has its own physical-button memory. The first holder presses once and the last holder releases
once, at the stored point when that holder is the Pencil. Pen motion changes no other source's memory.
A tip down from another pen id cancels the silent pen before taking over. Every mouse motion first
updates the source's holder memory, then combines the event's left bits with the right-button holders.
Pen motion changes no memory. A press is not blocked by its own memory. A removed mouse loses its holder
state without a synthesized button release, leaving left-button behavior unchanged. Hover end never
releases a squeeze. UIKit reports a lost squeeze as Cancelled.

An enabled squeeze cancels only the matching Pencil contact, identified by `SDL_PEN_TOUCHID` on the
finger event. A real finger contact keeps its owner. The rest of the cancelled contact sends no tap,
hold or drag. A finger touch, pen proximity out, mouse leave or focus loss ends hover. Pixel size,
orientation and display scale changes release a squeeze at its stored place and clear both cached
points. `PenInput` holds this state without SDL or UIKit. Every hover exit restores the pointer owner
from before the hover: touch when no real mouse was active, else the real mouse. Pen motion with the
same pen id and a nonzero timestamp as the tip up belongs to the lift and never starts hover. SDL
emits that motion immediately after the tip up. The stored pair clears after one match, so zero
timestamps never block later hover.

The iOS host attaches `UIPencilInteraction` to SDL's view and sets its delegate as a property because
the delegate constructor needs iOS 17.5. It owns a Pencil hover recognizer that recognizes alongside
SDL's recognizer. Any attach failure logs one line and leaves the game running. Hover end includes
Ended, Cancelled and Failed. Squeeze APIs are guarded for iOS 17.5, which includes the newer tap callback.
Actions wait in the host until the next `PumpEvents`. Begin and double tap need focus at the drain,
including a focus loss already queued in SDL. Hover end and squeeze end always run, even while a message
box is open. Opening a message box drops pending actions and releases a held squeeze at once. While the
box is open, new actions are dropped except those ends. `SDL_EVENT_DISPLAY_ORIENTATION` calls
`DisplayChanged`, which releases a squeeze and clears cached points even when the pixel size is unchanged.

### 3.1 The menu bar of macOS and iPadOS

`GameCommands` is a list of what the player can ask of the game from outside of its picture. Each command says its name in the
language of the game, whether it is possible now, whether it is checked, its key and what it does (`Aow.Game.UI.Commands`). The
menus show that list and know no rule of the game. `MacMenuBar` and `SystemMenuBar` (iPadOS 26 and later) are the two menus. The
other systems create no list. The screen that asks for the game files (section 7.1) comes before the list, so the menus are not there yet.

| menu | rows | key | possible |
|---|---|---|---|
| File | Open... | Command+O | where the player can open the dragon menu, at the title, and on the page that starts a scenario |
| File | Save... | Command+S | where the dragon menu can save: on the world map in the turn of the seated player |
| Edit | Paste | Command+V | while a text field of the game takes the keys |
| View | each scale of the video settings with its picture size, the one in use checked | none | at the title and where the player can open the dragon menu, and over the open video settings |
| View | Full Screen, checked in full screen | Control+Command+F | everywhere but in the film. The row is there where `FullscreenCapability` is Changeable |
| Help | General Use of the Interface, Main Map Window and the six texts of the panels, in the language of the texts | none | at the title and where the player can open the dragon menu, and over the open help window |

A command runs between two updates of the game. `MainForm.DisplayUpdateFrame` takes what the menu posted and asks again
whether it is possible, because the game went on since the menu opened. It closes an open dragon menu, as a pick in that menu
does. The menu gets a new state only when a row changed. While a menu of macOS is open, the system holds the loop of the game.

A command does what its twin in the game does. Open uses the routine of the Load dialog with its checks and with its question
about a game that is not saved. Save goes through `SaveGameTokenEvent`. A scale is stored as a pick of the player and applies at
once, without Apply, and an open video dialog shows it. At the full screen title it is stored, and the title keeps its size
rule. Full Screen is Alt+Enter.

**Files of other folders.** The game writes by itself only inside its own folder. A file outside is read where the player opens
it and written where the player saves it, each time by a pick in a dialog of the system.

- An opened file outside stays where it is, and the game remembers its path as the name of the game. Autosave goes to
  `Save\autosave` as always. The exit asks for a name in `Save`, because the name lies outside (section 7). A turn of an e-mail
  game asks for a name in `EmailIn` in the same way. The list of the dragon menu stays at its folder and does not show the file,
  and the Save dialog proposes its name without the path. That name is the one of the game that runs. A pick that opens nothing
  does not change it (`deviations.md` section 384).
- Save... writes a copy for elsewhere. The game writes the save into `Outgoing` in its user folder, and the system takes the
  finished file to the picked place. The running game keeps its own name, so Save... changes nothing in the list of the dragon
  menu. The next Save... of the same game proposes the last name. The system asks before it replaces a file.
- The game counts as saved only when the player has the file, and only when it did not change since the write. Cancel, an error
  and an end of the program leave it as not saved, so the exit asks about it.
- One dialog of the system is open at a time, and the time from the pick of Save... to the answer counts as one dialog. Open and
  Save are off in this time. The game runs on behind the dialog. A dialog that the system cannot show answers as an error.
- A file without the extension of a save is never written. When the name that the dialog returns does not have it, the game adds
  it, and when that file exists already, the save fails with a message, because the dialog did not ask about that name. The panel
  of macOS asks about the name with the extension, also when it hides it.
- `Outgoing` keeps the finished file when the program ends before the answer. The next start empties the folder.

macOS uses the dialogs of SDL. On iPadOS `DocumentDialogs` shows the picker of the Files app. Another thread reads the picked file
inside its security scope and through a file coordinator, which waits for a file that a cloud service has not loaded yet. The
game opens a copy in the temporary folder, because the permission ends with the read.

**The rows of the system.** SDL makes the menu of the program and the Window menu on macOS. About shows the icon, the name and the
version also for a program that starts from its plain folder. The Settings row of SDL does nothing and is removed. The Full Screen
row of SDL is replaced by the one of View, and the system adds none of its own. iPadOS loses Format and the Settings row, which
opens the page of the program in the settings of the system, and its File, Edit and
View hold only the rows above. Its Help keeps the search field. Hide, Quit, Minimize and the rows of windows stay as they are and
stay in the language of the system.

**Keys.** On macOS and iPadOS a key with Command never reaches the game, so Command+S is not S. Command+V of the menu pastes once.
Without a menu, the key still pastes.

UIKit looks for a key of the menu from the first responder on, and the picture of SDL is none. `KeyView` is an empty view below
the picture that takes this place while no text field has it. It gives each press to SDL as before, and a press with Command to
UIKit too. It goes back to its place when a text field closes, when a picker is gone and when the window comes back. iPadOS gives
the text of the clipboard to a program only at a wish of the player, and it knows Command+V and its own action `paste:` as one.
The Paste row has that action, and the game gets the text that `SystemMenuBar` reads inside of it.

### 3.2 Opening files

Every file that comes from outside of the game goes to `MainForm.OpenFile(path)`.

| way in | systems | who passes it on |
|---|---|---|
| the start argument | all desktops. Windows and Linux open a file this way | `Program`, `MainForm.FormShow` |
| a drop on the window | all desktops | `SdlDisplayHost`, `SDL_EVENT_DROP_FILE` |
| a file of the Finder | macOS | the same event. SDL takes the open event of the system |
| a file of the Files app or of another app | iPadOS and iOS | `SceneFiles`, which takes the addresses of the scene from SDL |
| Open... | macOS and iPadOS | `OpenCommand` |

`ArrivingFile` holds one file. Of several files the last one wins. The file waits until the player can open a file by hand: behind
a dialog, a battle, a page of a town and the question about the game. It ends the intro as a click does, and a start with a file
shows no intro. The screen that asks for the game files (section 7.1) keeps a save or a map and gives it to the game.

A save opens as from the Load dialog. A map opens the page that starts a scenario, with the map chosen for a game of one player
on this computer. Nothing starts without the player. The map stays where it is, and the settings have its whole path. The game of
such a map is as any other: autosave goes to `Save\autosave`, and the exit asks for a name. A game that is not saved asks first.

A file that does not open gives a message with its name, and the title, the page or the game stays as it was. This covers a map of
a battle, a damaged file, a file of a newer version, a file that is gone and every file that is no save and no map. The
sentences are those of the Load dialog. A lone start argument that is no option is a file too, so a wrong file gives the message.

**What the systems know.** `GameFileType` (`src/AppIcon`) is the one list. OpenAoW owns `.oasg`, `.oacg` and `.ohsm`. It offers
to open `.asg`, `.acg` and `.hsm` of the original and stands behind each other program for them.

| system | entry |
|---|---|
| macOS | document types and type identifiers in the `Info.plist` of the bundle, and the icon `OpenAoWDocument.icns`. The saves and the maps are black in the dialogs of the system |
| iPadOS, iOS | the same entries in `src/Ios/Info.plist`. The system makes the icon from the one of the application. Files open in place, and the folder of the game stays shared |
| Linux | `org.int19h.OpenAoW.xml` for the shared MIME database, and `MimeType` and `%f` in the desktop entry. Nothing sets a default |
| Windows | nothing. The game registers no file type by itself, and it has no page where the player asks for it. "Open with" works |
| Android | nothing. It needs an intent filter, and a copy of the `content://` address through its resolver |

On Windows and Linux a file that the player opens while the game runs starts a second game. macOS, iPadOS and iOS give it to the
running one.

## 4. Clock and pacing

`IClock.ElapsedMilliseconds` is `SDL_GetTicksNS` divided down (the original's
`GetElapsedMilliSeconds` used `QueryPerformanceCounter`); `IClock.WaitMilliseconds` sleeps with
`SDL_DelayPrecise` for all but the last 2 ms of a wait and spins the rest, which the frame limiter
of `graphics.md` 7.2 relies on. `Sleep(0)` and `Sleep(1)` in the frame procedure become a yield and
a 1 ms delay. `Now`, `Date` and `Time` do not occur in the game code; `timeGetTime` occurs only in
the editor's profiling and the DirectPlay ping (`testing.md` 3.3). The headless host's clock is fixed
(`testing.md` 3.2).

## 5. Audio

### 5.1 The contract

`Sound.pas` is transpiled: `TSampleData`, `Sample`, `TSoundSystem` (abstract), `TSongPlayer`,
`SongList` (Delphi `TSonglist`), the samples (`CreateSampleData`, `PlaySample`, `PlaySampleEx`)
and the unit routines (`InitializeSoundSystem(Name, Settings)`, `ProcessSound`, `SetMusicVolume`,
`FadeMusicVolume`, `PlaySong`, `PlaySongEx`, `StopSong`, `BackupSongStatus`, `RestoreSongStatus`
and the rest). `GalSndS.pas` and `Galaxy.pas` are dropped and `TSdlSoundSystem` registers itself
under the name `'Galaxy'` as well as `'SDL'`, so the transpiled `FormCreate` finds it. The
behavior it must reproduce is the Galaxy backend's, read from `GalSndS.pas`:

| operation | Galaxy backend | port |
|---|---|---|
| `Activate(Settings)` | `glxInit`, sample volume 127, music volume 127, then `SetSoundSettings` | open the device |
| `SetSoundSettings` | output flags mono or stereo, 8 or 16 bit, high quality; `SampleVoices` (16 in the game); `SampleRate` 22050 or 44100; a 200 ms buffer with DirectSound, 20 ms without | an `SDL_AudioStream` at the requested rate and format, 16 voices, buffer about 50 ms. The four quality presets the main form builds from the `Sound Quality` setting (1: mono 8-bit 22050, 2: mono 16-bit 44100, 3: stereo 16-bit 44100, 4: stereo 16-bit 44100 high quality) are kept |
| `SetMusicVolume(V)` | clamps 0..100, scales to 0..127, applies at once unless a fade-in is pending | the same scale, applied to the song's gain |
| `SetSFXVolume(V)` | 0..100 to 0..127 | master gain of the sample voices |
| `FadeMusicVolume(Volume, Speed)`, `PlaySongEx(File, FadeOut, FadeIn, Loop)` | Galaxy ramps the music volume with a speed parameter; a song change with `FadeOut` sets the status `pssWaitingForFadeIn`, ramps the volume to 0, and `Process` starts the new song with `FadeIn` once the ramp reaches 0, restoring the saved order position with `glxControlMusic(1, Order)` | the same state machine, transcribed. The ramp speed unit of Galaxy is not documented; the port ramps linearly over `Speed` frames of its mixer callback and tunes the constant by ear against the original (section 11) |
| `PlaySong` | stops and unloads the current music, opens `BaseSoundEnginePath + FileName`, loads the module, loop flag through `glxControlMusic(3, 0 or 1)`, starts | libopenmpt: load the `.IT`, set repeat count 0 or infinite, render into the mixer |
| `BackupSongStatus`, `RestoreSongStatus` | file name, loop, volume and order position | the module's current order from libopenmpt |
| sample `Play` | panning left 0, center `$4000`, right `$7FFF`, surround `$8000`; volume `Round(V * $7FFF / 100)` or the sample's own; looped samples set the loop over the whole sample; `glxStartSample` on a free voice | a voice with the same gain and pan, surround treated as center |
| `SetVolume`, `SetPanning` on a playing sample | `glxControlSample(Voice, -1, Volume, Pan)` | adjust the voice |
| `Stop`, `GetPlaying` | voice stop and status | the same |
| `SampleData.Create(Name)` | `glxfOpen(BaseSoundEnginePath + Name)` and `glxLoadSample`: a RIFF WAV file | the WAV reader of section 5.2 |
| `CreateEx(Format, Data, Size)` | a raw PCM buffer with a `WAVEFORMATEX` | the same buffer path |
| the DirectSound buffer of `AoWIntroScene.pas` | a looping buffer beside Galaxy that the film fills, at full volume | `OpenStream(Format, Milliseconds)`, a stream in the mixer at the music volume (section 6) |

### 5.2 The assets

`Sfx\` holds 214 WAV files (59 MB): 147 stereo 16-bit 44100, 58 mono 16-bit 44100, 6 at 22050 or
odd rates (39062, 28409), 2 mono 8-bit 16000, and one stereo 8-bit 44100 file in mu-law (format tag
7). The reader accepts PCM 8 and 16 bit and mu-law, any rate, and the mixer resamples to the output
rate with linear interpolation. `Songs\` holds 24 Impulse Tracker modules (22 MB; `TITLE.IT` for the
title scene, `Combat\` for battles, `Special\Sunset.it`). The game refers to sounds by relative path
(`'Sfx\EVENTS\NEWEVENT.WAV'`, `'Sfx\Int\Pagef1.wav'`, `'Songs\Combat\Defend.IT'`) with inconsistent
case, resolved by the file service of section 7.

### 5.3 Fidelity

Music is not held to the oracle: libopenmpt's rendering of an `.IT` differs from Galaxy's in
interpolation and effects, and `../design.md` open question 4 accepts that. Sound effects are a
mix of the original samples at the original gains and pans, so their content matches up to
resampling. Neither affects the save or frame oracles.

## 6. Video

`IMAGES\SCENES\INTRO.AVI` is the only film of the game: 94 MB, 640 by 480, 15 frames per second,
2,033 frames, video `IV32` (Indeo 3.2), sound PCM stereo 16-bit at 22,050 Hz. `Video.pas` (665
lines, Video for Windows) and the DirectSound buffer of `AoWIntroScene.pas` are rewritten in
`src/Game/Video`, in C# without a native library:

| type | what it does |
|---|---|
| `AviFile` | reads the headers and the index and keeps the position of every frame and sound part. It reads one part at a time, so the film never lies in memory as a whole. A file without an index is searched from the start |
| `Indeo3Decoder`, `Indeo3Tables` | decode a frame into planes of seven-bit brightness and color difference values. They are adapted from the decoder of FFmpeg (`libavcodec/indeo3.c`, LGPL version 2.1 or later), and the planes equal FFmpeg's bit by bit over the whole film. Damaged data throws `InvalidDataException`: every read has a bound and every step of the cell tree uses up data |
| `FilmColors` | turns the planes into the 555 format of the back surface. The values are those of ITU-R BT.601, one color stands for four by four pixels, and the low bits are cut as in `PixelRemap` |
| `FilmPlayer` | the part of `TVideoPlayer` that the intro uses: the position, the sound stream, the current frame and the drawing |

`IntroScene` opens the film and plays it with half a second of black before it. Per frame it calls
`Update` and `Show`. The picture keeps its size and lies in the middle of the back surface, on the
background of the window manager. In full screen with resolution switches on, the scene is 640 by
480, so the presenter scales the film to the screen as it scales every scene. With the option off
the surface keeps the chosen display size, as in the original. A frame shows from half a frame
before its time, and the film ends at the end of the pictures or the sound, whichever is later.
Escape, the space bar and every mouse button skip it.

The sound goes through the mixer. `SoundSystem.OpenStream` returns an `ISoundStream`, a ring of five
seconds that the film fills while it plays. It plays at the music volume. A change of the volume
takes effect while the film plays, and the film is silent when the music is off (`deviations.md`
section 118). Sound quality 0 has no sound system, so the film is silent.

The sound leads the picture, also while the volume is 0: the stream reports between which two
positions the player hears it (the mixer hands out blocks of 50 ms and the output holds two of
them), the game clock moves the film between them, and the film never goes back. When the game
stops for a while, the sound plays on for up to five seconds and then waits, and the picture goes on
from the heard position. Without sound the picture jumps ahead by the pause, as in the original. An
output that takes no sound for two seconds is given up, and the film goes on silent.

A file that is missing, is no such film or cannot be opened leads to the title scene at once, with
one line in the log. Damage inside the film ends it there, with one line in the log.

The film plays only when the desktop program asks for it (`MainForm.Create` with `playIntro`), and
`Skip Intro` and debug mode are off. The tests, the frame fixtures and the headless host do not ask
for it.

## 7. Files and paths

`IRtlHost.Files` is a virtual file system with these rules:

1. Two layers: the game root (read only) and the user data directory (read and write). A read looks
   in the user layer first, then the root, so a user file shadows a shipped one of the same
   case-insensitive relative path. A write goes to the user layer, creating directories, and a
   shipped file is never written. A delete of a shipped file leaves a marker in the user layer
   (point 9). Directory listings merge both layers and leave out a shipped file that a marker
   hides. Reading, listing and previewing copy nothing into the user layer. On Windows the user layer defaults to
   `%LOCALAPPDATA%\OpenAoW`, on Linux `$XDG_DATA_HOME/openaow` (`~/.local/share/openaow` when the
   variable is unset or not absolute), on macOS `~/Library/Application Support/OpenAoW`
   (`SdlHost.DefaultUserDirectory`). `--user-data <dir>` picks another user directory, and
   `--single-directory <dir>` puts both layers on one directory, which is how the oracle runs
   reproduce the original's layout (`testing.md`). The Headless host layers the game root under
   the run directory. A desktop host also opens an explicitly named host file or directory outside
   both layers for reading. This covers a command-line save and the Root Directory and Startup
   Directory settings, including relative reads after SetCurrentDirectory. A relative command-line
   save first resolves against the process working directory. Reading beside the named outside
   folder, dot-dot included, stays read-only. Every mutation of that external path is refused.
   Section 3.1 has the rules for a save that the player opens or saves outside. The attachment folder stays inside the user directory because Check E-mail deletes each source attachment.
2. Case-insensitive names, both separators. The source spells `Int\`, `INT\`, `Sfx\`, `Sfx\`,
   `IMAGES\SCENES\INTRO.AVI` against an install that has `Images\Scenes\Intro.avi`. The service
   resolves each path component live. Two names that differ only in case have one winner, the
   ordinal-first entry, including a lookup that spells the other name exactly. A lookup and a
   listing pick that same name. The extra listing that finds the winner runs only for a directory
   that can hold both spellings. A user entry still
   shadows a shipped entry of the same case-insensitive path. The user layer's listings are not
   cached, so a file another program creates, renames or deletes is seen on the next lookup. The
   game root's own tree is read once at startup. The SDL host and the headless host install this
   layered service, and player paths use it. PhysicalFileSystem is the default and the tool host.
   On Windows it keeps the given spelling. On other hosts the directory listing is the case
   source. The lookup does not infer case sensitivity from the operating system. File.Exists
   is true for another spelling on a case-insensitive volume, so it is not the case test. A
   case-sensitive APFS volume and a case-insensitive Linux mount both take the name the listing
   stores. An exact spelling wins. A name that matches neither exactly takes the ordinal-first
   twin. A part the listing does not hold, and a listing that fails, keeps the given spelling.
   A name compare folds to Unicode form C and then uses ordinal ignore case, so two names that
   are canonically equivalent are one name, as on APFS. The process runs with invariant
   globalization, and the runtime normalizer returns its input unchanged, so the fold is the
   Unicode 17.0.0 form C tables. Ordinal ignore case stays the case rule. Turkish dotless
   i and German sharp s follow the .NET ordinal case rule, and that rule can differ from a
   volume's own folding.
   The walk does not follow a symbolic link, so an ancestor such as /var stays the path the
   caller gave. It does not apply the layered raced-delete guards.
   On non-Windows hosts a single name part holds no backslash and no colon. The game stores its
   startup directory and its set name in Delphi form, where both characters read as separators,
   and the file service reads them as separators at open time. A folder or file with such a
   character in its name gets no support on those hosts. The shipped data holds no such names,
   and a Windows name part bars both characters already.
3. An emulated current directory. The game calls `SetCurrentDir` 20 times and `GetCurrentDir` 8
   times: to the startup directory, to `Scenario\Custom\`, `Scenario\Campaign\`, `Int\Scenes`,
   `EmailIn\`, `Songs`, and the file dialog (`AoWFileDialog`) browses with `SetCurrentDir('..')`,
   drive letters and `ExtractFileDrive`. The shim's `SetCurrentDir`, `GetCurrentDir`,
   `ExpandFileName` and `ExtractRelativePath` work on a current directory kept by the service,
   never on the process's. The drive list offered to the file dialog is one virtual drive, the
   game root, on every platform, and `ExtractFileDrive` returns its letter.
4. The directory search `IFileSystem.FindEntries` (Delphi `FindFirst` and `FindNext`, replaced by
   issue 193) returns entries in upper-cased name order (`rtl-shim.md` 3.5), merged over both
   layers, with `FileAttributeDirectory` honored. It never lists the reserved folder of point 9
   and never lists a shipped file that a marker hides. A folder or a file that the host refuses to read, and a link, is
   missing from the list, and one warning in the log gives its path and the reason. The same path and reason come once. A
   folder in the installed `Text` that fails for any reason does not stop the start, and of two names there that differ
   only in the letter case the first one counts. Two such names in a listed folder of the player follow the same rule, and
   one warning names the one that counts and the one that does not. Names in two layers are one name too when they differ only
   in the letter case. The player's one wins over the one of the game, as with equal names, and no line in the log tells it.
   Any other refused folder of the install stops the start.
   Code that looks for a free name before a write asks `IFileSystem.PresenceOf`. It answers `Free`, `Taken` or
   `Unreadable`. A name that the host lists and does not show, a link, a folder with a refused list and every name in
   such a folder are `Unreadable` (issue 800). The save window then writes nothing and says why, in the words of
   `PortText.SaveFolderUnreadable` or `PortText.SaveNameUnreadable`. Check E-mail takes the next name in `EmailIn`. It
   leaves the attachment where it is while `EmailIn` itself cannot be read, and the log has the path.
   The load window and the save window delete the selected save through `PlayerSaves` (`deviations.md` section 381). The rule is one place. The file is the player's own file in `IFileSystem.SaveFolder`, and the companion beside it ends with `.seat.json`. An installed file of the same name stays. A link out of the player's folder is refused. The window asks with the name of the save, and No is the default.
5. The directories the game uses: `Release\` (`RELEASE.HSS`, `GENERAL.PFS`), `Scenario\Custom\`,
   `Scenario\Campaign\`, `TCMaps`, `Save\` (saves and autosaves, user layer), `User\` (`.ahl` hero
   and `.ail` item lists, user layer), `EmailIn\` and `EmailOut\` (play by e-mail, user layer),
   `Images\`, `Int\`, `Dict\`, `Sfx\`, `Songs\`, `DEBUG\` (sync logs when enabled, user layer),
   `Postmortem\` (a save written after an ignored input exception, user layer, never a player save
   and never the autosave).
   The port does not scan the original's `PLUGINS` directory (section 9). `.hsm` maps and `.hss`
   sets are listed by a recursive scan
   (`HSEngine.pas:4968`) that reads each candidate's header, so every `.hsm` under the scenario
   directories is found regardless of name.
6. Mobile later: the root layer is a zip the user supplies (`../design.md`), read through the same
   interface; the listing and the case-insensitive lookup come from the archive's central directory.
7. Diagnostic logs. `openaow.log` is the current run. Creating a host factory at every game start
   shifts the previous current file to `openaow.1.log`, increments the older numbered files and
   deletes the file beyond the kept count. The factory holds an advisory lock on `openaow.lock`
   while it owns the current file. A second factory that cannot take that lock skips rollover and
   uses a unique `openaow.pid.<pid>.<guid>.log`. Rollover touches only its numbered names. The main
   lock holder removes a process log only after its owner has exited, which also releases its lock.
   A network drive that does not carry `flock` between machines is outside this guarantee. The
   process-log cleanup has that same limit. The operating system releases the lock when the owner
   closes it or exits, including a crash. The
   default count is 10 numbered files. The desktop
   directory defaults to the user data directory and the headless directory to its run directory.
   `FileLoggerSettings.Directory` and `RetainedFileCount` configure these values in code.
   `OPENAOW_LOG_DIRECTORY` overrides the directory and `OPENAOW_LOG_RETAINED_COUNT` overrides the
   count, which ranges from 0 to 100. An invalid value keeps its default and logs an Error. A
   directory or file that cannot be opened leaves console-only logging. A locked current log skips
   rollover and uses the unique process form for that process. Test, fixture and tool hosts ignore both
   environment overrides and give the file provider a separate test directory, never the playtest
   directory. The next playtest build's `play.cmd` has no `last-run.log` redirection because console
   and file logging are both active without shell redirection.
8. A name the host file system refuses is a missing file for every query. An explicitly named
   external host path instead follows the read-only input rule of point 1. `FileExists` and
   `DirectoryExists` return false for a refused name. `GetAttributes`
   returns -1. `LastWriteTime` returns null. `Enumerate` and `FindEntries` return an empty listing.
   `Layer` returns `none`. `SetCurrentDirectory` returns false and leaves the current directory. A
   read of that name, `ShareDenyWrite` included, throws `FileNotFoundException` whose text is
   `No such file`. A create or a write of a malformed name throws `IOException`, which the save
   path already handles. A create or a write of a drive letter other than the virtual drive throws
   `UnauthorizedAccessException` with the text `Unknown virtual drive.`. The save path already
   handles that exception, and the host check pins it. A query does not throw. Three queries write the warning of
   point 4 for a name that the host refuses and for a link: `FileExists`, `DirectoryExists` and `Enumerate`, and
   `FindEntries` through these two. `GetAttributes`, `LastWriteTime`, `Layer` and `SetCurrentDirectory` write no line.
   No query writes a line for a missing or a malformed name.
   OverflowException from an attribute read or a directory listing is one of those failures, and
   it keys on ownership of the node itself.
   Windows refuses the Win32 invalid file name characters,
   `?` included. A colon is a drive mark only as the second character, so `ab:c` is a refused name
   and `a:b` is drive `A:`. Linux and macOS accept `?`. .NET on those hosts refuses only NUL and
   `/` in a name part, so `:` is a real character there. Historic HFS refused `:`. APFS does not,
   and the physical service does not add that refusal. The layered service refuses a colon in a
   name part on every host, because the game reads a colon as a drive mark. `ExpandPath` stays a
   path computation. On this runtime it accepts `ab:c` and `a?b` as path text, and the query
   refusal is a separate check. A query whose walk meets a link that `RejectLink` refuses returns
   the same failure value and does not throw. `FileExists`, `DirectoryExists`, `GetAttributes`,
   `LastWriteTime`, `Layer`, `SetCurrentDirectory` and `Enumerate` follow that rule. A read or a write of that link still throws. `RejectLink` refuses a layer root that is itself a link, and
   a link below a layer root. It does not refuse an ancestor of the root. On macOS and on iOS,
   `/var` is a link to `/private/var`. A layer under `/var/folders` or under
   `/var/mobile/Containers` is a normal directory and is accepted. A link inside that layer is
   still refused. Windows reads the reparse bit with `GetFileAttributesW`. That one call
   returns the bit of the name itself, including a dangling link, and it does not throw. A
   missing name is not a link, and a dangling junction keeps the bit, so a lookup of a missing
   name is not a gameplay fault. Unix reads `FileSystemInfo.LinkTarget` and does not call
   `GetAttributes`. `File.GetAttributes` throws for a missing name, and a caught throw is still
   a gameplay fault, so the check does not call it. A junction stays refused. A dangling link
   at a layer root or inside a layer is refused, and the snapshot skips a dangling link inside
   the game root. The game file service keeps the stored spelling from `GetFullPath` for later
   work. The constructor compares the two roots on their canonical forms, after resolving links
   in the existing ancestors and taking the listed case. A fully qualified path that already
   lies inside a stored root spelling skips the link walk. A remainder inside the game
   root takes the spelling the install snapshot stored. A name the snapshot does not hold
   keeps the given spelling, so a link stays in the path. A remainder whose form C length
   differs from the given text is listed live, and a link stops that listing. A remainder
   inside the user directory is listed live in the same way. Any other path that enters from
   outside those stored roots is followed only until the accumulated path equals one canonical
   root, and the unconsumed parts then take the listed spelling in the same way. A link below
   the root stays in the path for the layer to refuse.
   A path derived from a stored root stays lexical. `SafeOutput.Resolve` walks to a fixed
   point. Each existing part takes the listed case, and the parts of a link target go back
   through that listing. A dangling final link resolves by its target text. More than 40 link
   steps is refused and the path is named. A cycle reaches that same bound. A path under `/var/folders` or
   `/var/mobile/Containers` comes back under `/private`. That canonical path is what makes an
   output that is the input under another name collide. On the physical
   service, `ExtractRelativePath` returns the destination unchanged when either name is refused,
   and `CreateDirectory` returns false for a refused name. A player-typed save name that expansion
   refuses shows the same file error as a failed write, the text `The file cannot be written` with
   code `E_OUTPUT`, and the dialog keeps `LastFileName`, `Directory` and the typed text. A refused
   command-line name is a missing file, so startup does not load it. On Windows, `HostRefuses`
   skips a leading `\\?\` prefix before it walks invalid characters, so an extended path to a real
   file is found. A bad character after that prefix is still refused. A stored file name on the exit prompt and on the save dialog, when expansion refuses it, stays the unexpanded name, with no postmortem and no fault mark. A stored map or campaign name on the load dialog, when expansion refuses it, stays the unexpanded name. The compare reads it as a different file and the load goes on, with no postmortem and no fault mark.

9. Deleted files. The game never writes the game root, so the delete of a shipped file leaves a
   marker. A marker is an empty file in the reserved folder `.openaow-deleted` of the user
   directory, at the relative path of the shipped file and in the spelling the install stores. The
   marker `<user>/.openaow-deleted/User/Heroes.ahl` hides `User\Heroes.ahl`
   (`LayeredFileSystem.DeletedFolderName` holds the folder name).
   - Lookup. A user file of the name always wins. Without one, a marker hides the shipped file for
     `Open` (a read, and a write that copies the shipped file first), `FileExists`,
     `GetAttributes`, `LastWriteTime`, `Layer` (`none`), `HostPath` (the place a write puts it),
     `Enumerate` and `FindEntries`. A marker hides a file only: a marker with the name of a shipped
     folder has no effect. A marker that is a folder or a link counts as no marker. A marker file is
     tested by its name only and never opened, so its content and its permissions do not matter, and
     a marker folder that cannot be entered or listed counts as no marker. The marker folder is read live and never cached, like the user layer, so a marker
     made or removed by another program is seen on the next lookup.
   - Case. A marker is found part by part like a user file, so `user/HEROES.AHL` hides `User\Heroes.ahl`.
     Names that differ only in case have one winner, the ordinal-first entry, in the marker folder
     as in a listing. A lookup and a listing pick the same marker, and a winner that is a folder means
     no marker.
   - `DeleteFile` makes the marker first and then deletes the user file if there is one, so a crash
     between the steps leaves the user file visible. A marker that exists already is success. A name
     that no layer shows is missing, so a delete of a hidden name fails like a delete of any missing
     file, and the second of two deletes returns false and changes nothing. A file that only the
     user folder holds gets no marker, because there is no shipped file to hide. A delete never
     writes, renames or deletes anything in the game root.
   - `RenameFile` fails and changes nothing when the new name is shown by any layer, a file or a
     folder, in the game root or in the user layer. A name that a marker hides is free, and a rename
     that changes only the case of a name is allowed. A file of the user folder is moved, never
     copied. When a shipped file has the old name too, the marker is made first and the user file is
     moved second, so a crash between the steps leaves the old name visible through the user file
     and loses no name. If the move fails, the marker stays and has no effect, the user file stays
     at the old name, and nothing exists at the new name. A Unix host moves by a hard link to the
     new name and then removes the old name, so the service removes the new name again when the
     second step fails. A file of the game root only is copied to
     a temporary `<new name>.openaow-tmp` beside the new name (the suffix of the replacement of a
     save), the temporary is moved to the new name, and the marker is made last. A copy that fails
     leaves no file at the new name and no temporary, and a crash between the steps leaves both
     names and never none. A crash during the copy can leave one stale temporary, which the next
     rename of that name overwrites. A rename that changes only the case of a shipped name copies the
     file and makes no marker, because the copy is the user file of that name. Every case keeps the
     time of last change of the file, which the save list sorts by.
   - `ReplaceFile`, `Open` for create, `CreateDirectory`, `RemoveDirectory` and `SetAttributes` work
     in the user layer only and read no marker. A write of a hidden name makes a user file, which
     wins, and the marker stays beside it with no effect. A later delete of that name finds the
     marker made already and deletes the user file.
   - Undo. The player removes a marker file, or the whole folder, and the shipped file shows again
     at the next lookup.
   - One folder for both layers (`--single-directory`) has no markers. A delete is a delete, a
     rename is a move, and a marker folder in that directory hides nothing.
   - The reserved folder is the first part of a user-layer path only. It is in no listing, in the
     game root or the user layer, with one folder for both layers too. No game path enters it.
     The check runs on the parts with the case fold of point 2, and on Windows a part with trailing
     dots or spaces is the same name, because Windows drops them. A path that enters the folder
     and leaves it again with dot-dot is refused as well. A refused name is a missing
     file for every query (point 8), a write or a create of it throws `IOException`, and `UserFolder`
     returns null for it. The same name below the first part is an ordinary name.
   - A temporary, a staged copy and an e-mail attachment are files of the user layer. A delete of
     such a file makes no marker unless a shipped file has the same relative path.

`FastLoadFileStream` (Delphi `TFastLoadFileStream`) and `TFileStream` open through the service. `DeleteFile` has six production
sites. They delete the item lists of the player (`ItemLibraryManager.DeleteLibrary`, two names), the temporary of a replacement
(`FileBoundary.Replace`), the staged copy and the source attachment of a check of e-mail (`Pop3Dialog`, two sites) and the
outgoing turn file after it is sent (`PbemPlayerControl`). The item lists live in `User\`, which the install can hold, so that delete
makes a marker for a shipped list. The temporary and the staged copy carry suffixes of the port that the install never holds.
`RenameFile` has one production site, the move of a staged attachment to a kept name in `Pop3Dialog`.

Saves, maps, campaigns, the scenario set and the user lists pass through the game's file boundary
(`own-formats.md` 4.1 and 4.2), which layers two services on this one:

- Replacement. `IFileSystem.ReplaceFile(source, target)` moves a finished, closed file over its
  target in one step. The default implementation returns false. `LayeredFileSystem` resolves both
  paths in the user layer, so the move stays on one volume and replaces only the user copy, and
  `PhysicalFileSystem` moves with overwrite. A save converts, validates and serializes the
  document first, then writes the sibling temporary `<name>.openaow-tmp` through the service,
  flushes it to the disk, closes it and replaces the target. A failure at any step keeps the old
  file and removes the temporary, and a service without the primitive refuses the save, so a
  save never truncates the file it replaces. An original save in the user layer saved under its
  own name becomes an own document. A shipped file saved under its name gets a user copy that
  shadows it.
- The file log. `IFileSystem.Layer(path)` names the layer a path resolves to (`root`, `user`,
  `single` or `none` in `LayeredFileSystem`, `input` for the Headless host's command-line save),
  for logs only. `OpenAoW --file-log <path>` and the Headless host's `--file-log <path>` write one
  JSON line per open, preview, header listing, CRC read and write at the boundary, refusals
  included: the operation, the path as the engine names it, the layer, the profile and the
  caller's use, the kind, the detected format, the version, the G1 result or why it does not
  apply, the validation outcome, the error code and diagnostic, and whether a preview came from
  the session cache. Paths appear in the log and in diagnostics, never in a document.

### 7.1 How a start on a desktop finds the game files

`DesktopGameFiles` takes the first place that applies, for a start that plays. The tools (`--verify`, `--fixture`,
`--smoke-test`) keep their own rule, `--game-root` or `AOW_GAME_ROOT`, and never ask.

1. `--game-root`.
2. `AOW_GAME_ROOT`.
3. The folder that the player chose before, `General/Game Folder` in the settings.
4. The files that the port unpacked before, in `<user directory>-GameData`. This folder is beside the user directory, because
   the two layers of the file system are apart.
5. An installed copy. The first that passes the check is used without a question, and a line in the log names it:
   - Windows, GOG: the value `path` of `SOFTWARE\GOG.com\Games\1207658883`, in the 32-bit view of the computer's registry.
   - Windows, Steam: `InstallLocation` of the uninstall entry `Steam App 61500`, in both views. Then the libraries that
     `steamapps/libraryfolders.vdf` lists below the folder of Steam, each with `appmanifest_61500.acf`.
   - Windows, the original game: `Root Directory` in `HKCU\SOFTWARE\Triumph Studios\Age of Wonders\General`.
   - Linux: the same libraries of Steam, below `.steam/steam`, `.steam/root`, `.local/share/Steam`,
     `.steam/debian-installation`, the two places of the Flatpak and the one of the Snap.
   - macOS: none. GOG and Steam have this game for Windows alone.
6. The screen.

The place of the first two is taken as it is. When it is wrong, the start ends with its error, and no other copy replaces it.
Every other place passes the check of a phone's import first (`GameDataImporter`), and it has to be apart from the user
directory. The registry and the folders of Steam are only read.

The screen (`DesktopImportScreen`) says what the game needs and has a button for a folder and one for a file. Both open the
dialogs of the system. SDL draws it with its small font, so it needs no file of the game. It follows the scale of the display.
Tab and the arrow keys move between the buttons, Enter and the space bar press one. Escape cancels an import. Without one it
ends the program without an error, as the close button does. The window cannot get smaller than its rows and buttons. A letter
of a path that the font lacks loses its accent, or shows as a question mark, and then the title of the window has the path. A system without a display gets the error that names `--game-root`, as before.

- **A folder** is used where it is, and the port never writes to it. A folder inside the game and a folder above it serve too,
  when one game is there. Another folder is refused, and the sentence names what is missing.
- **An installer of GOG or a zip file** is unpacked as on a phone, with the progress and a button that cancels.
- **The choice stays** for the next starts. `--choose-game` shows the screen again, and the old place stays valid until the
  player chooses another one. When the chosen folder is not there, the screen says so and offers to try again. No installed
  copy takes its place, because a drive that is not connected comes back.
- **One import at a time** over all processes. The open file `<user directory>-GameData.lock` is the lock. An import has it
  alone, and the games that play from the unpacked files share it. A start that meets an import waits at the screen, which says
  so, and plays when the files are ready. An import that meets a game that plays from the files is refused with that reason.
  The system ends the lock with its process, so a process that died blocks nobody. The file itself stays.
- **Damaged files** that the port unpacked are offered again at the next start, as on a phone. A folder of the player gets no mark.

Inside a Flatpak the dialog of the system gives a path below `/run/user/<id>/doc`. The portal keeps the right to such a folder
across sessions, so the path serves at the next start. No run inside a Flatpak has shown this yet.

### 7.2 How a start tells why it ended

A start that ends before the window of the game gives a sentence. `StartNotice` has the one rule for its place, and every
message of a start goes through it:

- **A box**, when nobody reads the output and the computer has a display.
- **The error output**, when somebody reads it: a terminal, a file or another program.
- **Never a box** in a run without a player: `--frames`, `--smoke-test`, `--fixture`, `--verify*` and `--help`. In a run with
  `--frames` the boxes of the game do not show either. They go to the log and get their default answer.

The box is the one of SDL. Without SDL it is the one of Windows, `osascript` on macOS, and `zenity`, `kdialog`, `xmessage` or
`notify-send` on Linux. In that case the error output has the sentence too, because none of them is certain to show it, and the
journal of the desktop keeps it.

A run has one box at most. When its outcome is settled, such as after a finished game, an error while it cleans up goes to the
error output alone.

**Windows.** The program is a console program, so a start from a console writes to it. Its manifest (`src/Aow/app.manifest`) has
`consoleAllocationPolicy` = `detached`, and Windows 11 24H2 and later open no console for a double click. On an older Windows
the program lets go of a console in which it is alone. A file or a pipe has a reader, the null device has none.

**macOS and Linux.** The null device, which Finder gives a program, and the journal of systemd have no reader. A program that
a desktop entry started has none either when the desktop names it in `GIO_LAUNCHED_DESKTOP_FILE_PID`. Another desktop that
sends the output to a file counts as a reader, and the sentence is in that file.

## 8. Settings

`GameSettings` (transpiled) reads and writes these values through `rwInteger`, `rwBool`,
`rwString`, `rwRect` and `rwBinaryData` under `\Software\Triumph Studios\Age of Wonders\<Section>`:

| section | values |
|---|---|
| `General` | `Debug Mode`, `Skip Intro`, `Auto Save`, `Auto Debug Save`, `Fast Movement Enabled`, `Log Token Events`, `Language`, `Language Tag` (of the port, `texts.md` section 5), `Game Folder` (of the port, section 7.1), `Root Directory`, `Startup Directory`, `Serial number`, `D`, and the binary blocks `Classic Window Popup Events`, `Simultaneous Window Popup Events`, `Combat Resolve Mode`, `Movement Speed`; plus the generic indexed stores `General\rectangles`, `booleans`, `strings`, `integers` used by the window layout and the multiplayer names |
| `Video` | `Scale`, `Display Mode`, `Large Title Screen`, legacy `Display Width`, `Display Height`, legacy `Allow Resolution Switches`, `Shadows Enabled`, `Surface In VMem` |
| `Sound` | `Sound Quality`, `Music Volume`, `Sfx Volume`, `Music Enabled`, `Sound Effects Enabled`, `Use DirectSound` |
| `Workspace` | `Detail Level`, `Main Window State`, `Main Window Position`, `Map Window Position` |
| `Email` | `SMTP Server`, `POP3 Server`, `POP3 UserName`, `POP3 Password`, `Local Email Address`, `Attachment Directory`, `Check Email Frequency` |

The shim's `Registry` stores them in `settings.json` in the user layer as `Section/Name` with the
value's kind (integer, boolean, string, rectangle, bytes). A rectangle that is not four integers
is refused with the other bad settings, so a later write does not throw. A missing value reads as
the original's default, which the transpiled getters supply. `AssociateMapFiles` (file association under
`\Software\Classes`), `RegisterDPlayLobbyServer` and `GetDeveloper`'s GUID key are no-ops.
`Display Mode` 1 maps to the fullscreen flag, `Use DirectSound` is read and ignored. `Scale` is the
preferred whole scale of issue 815. Legacy width and height migrate to it as `graphics.md` section
7.4 says. `Large Title Screen` controls the full-screen title rule. When it is absent, legacy
`Allow Resolution Switches` supplies the same 0 and 1 meaning. Saving writes only the new key. A
mode forced by `--fullscreen` or
`--windowed`, and a scale forced by `--scale` or `--target-device`, apply to that run. A forced value
that the player does not touch is not written at exit. Alt+Enter writes the mode. Apply in the video
options writes changed values only, and untouched Apply records nothing. Large Title Screen waits
for that Apply, while closing the dialog discards its pick. Default scale, mode and title values are
not written as player choices. Stored choices and migrated old choices persist. Phones and tablets
ignore legacy width and height during scale migration and keep the app's scale, while a stored
`Video/Scale` from the player applies on every device. The dialogs write
their values when the player confirms them. The volumes, the sound quality, the sound switches,
the window layout, the main window state, the multiplayer name and address, and the mode and scale
of the display wait for the exit. `MainForm.SaveSettings` writes them all. The exit calls it, and so does the way to
the background, because a phone ends an application there without an exit (`deviations.md`
section 324). `Video/VSync`
is the port's own setting, absent from the original: missing or nonzero means vsync on (section 3).

`Workspace/Main Window Position` stores the ordinary output width and height, without the window
frame, on exit and when the player enters full screen. A dragged size returns after full screen and
at the next start. Startup raises it to the minimum and limits it to the usable desktop. Legacy width
and height are the fallback when no valid stored size exists. Full-screen, maximized, minimized,
command-line and mobile sizes are not stored. `Main Window State` restores maximized state and
never stores or restores minimized state. A minimized close stores the state reported after
restoration, and full screen keeps the state of the window before it. A stored Minimized starts as
an ordinary window. A damaged position with missing numbers, text outside the integer range or an
overflowing difference gives no stored size and never stops startup. Only the rectangle's dimensions
are restored, not its screen position.

A settings file that is there and cannot be read at the start stays as it is for the whole run. The session has none of its
values, so a write would replace them with defaults. The player gets one message with the path (`HostText.SettingsUnread`). A file
that cannot be read or replaced at a later write stays as it is too. The values are valid in the run, and the next write
tries them again.

A file that is read and refused is copied to `settings.json.rejected` at once, and the player gets one message with the path of
the copy (`HostText.SettingsRefused`). The next write replaces the file. An outside edit that the game refuses during the run
gets a copy and a message in the same way. A copy never replaces an older one with other bytes. It takes the next free name,
`settings.json.rejected-2` and so on. Without a copy the file is not replaced. `RefusedFile` has the rule for the names.

## 9. Message boxes, plug-ins, networking, e-mail

Message boxes. `ShowMessage` has 173 call sites (AoWEPACK 105, AoW 43, AoWTCPCK 23), `MessageBox`
82 (AoWTCPCK 37, aowInt 36, AOWTools 7, AoWEPACK 2), `MessageDialog` 4. Most report exceptions or
engine errors, some are game messages (`GameSavedRStr`, `NoHeroAnswersYourCallRStr`). All go to
`IDialogService` (`rtl-shim.md`), which the desktop host implements with `SDL_ShowMessageBox`: a
modal call that blocks the game loop exactly as the VCL dialog did, returning the button for the 20
result comparisons. The headless host answers the default button and logs.

On an iPad held upright the application starts with an upright screen, and the system turns it to
landscape when a window is open and the run loop runs (issue 807). Loading keeps the run loop
waiting, so the turn came while the first message opened, and some of these messages got a height of
zero and a button that did not react. The iOS host runs the run loop before each message
(`SdlDisplayHost.MessageBoxOpening`, `ScreenTurn`) until the screen is in landscape. Before the game
window is open it shows an empty window for it, because nothing else asks for the turn. A screen that
stays upright ends the wait after 2 seconds, and the message opens upright. The wait runs the same as
an open message: SDL queues the input for the next frame, and the settings are saved when the player
leaves the application.

The playable SDL host catches an exception that leaves a pumped event handler. It logs the
exception at error level, writes a postmortem save under the user directory in `Postmortem`, shows
a message that names the file or says the save failed, and runs the next frame. Nothing on that
path starts the path again. A host whose player can open the folders names the full path. A host
whose player cannot names that save as Postmortem/ and the file name. The test hosts and the
headless host do not catch, so a defect still fails the run. From the first ignored exception until the process ends, the host draws a 2-pixel
flashing red border over the presented frame and outside the game surfaces, so a captured frame
does not show it. A later save in that process logs a warning that it was written after an ignored
exception.

A draw, and a per-frame call the game skips when it throws, is recorded once for each distinct
failure. The playable host tells the player once, after the frame. A host whose player can open
the folders names the full log path. A host whose player cannot leaves the log place out.
A draw has no postmortem and no fault border. The test hosts and the headless host do not catch.

Plug-ins. `LoadExternalPlugIns(StartupDirectory + 'PLUGINS')` scans for `.DPL` packages and loads
them with `LoadPackage`. The shipped game has no `PLUGINS` directory, and `AbilityP.dpl` in the game
root is loaded by neither executable (`data/initialization-order.json` lists 21 statically loaded
packages, AbilityP not among them). Native Delphi packages never load in the port, so it has no
package loader (#199): the startup scan of `PLUGINS`, `LoadExternalPlugIns`, the matching unload and
the package list are gone. The one built-in plug-in was `AbilityPlugin` (Delphi `TAbilityPlugIn`,
named "Abilities"), whose initialization and finalization only counted the engines that used it.
The `Plugin` (Delphi `TPlugIn`) registry and that plug-in are gone with the engine globals (issue
224). `PluginControl` (Delphi `TPlugInControl`, slot 7 of a scenario set) keeps reading and writing
the names of the plug-ins a set uses (`Release.hss` names "Abilities") and raises
`PluginMissingException` for any other name, as the original did for a set that names a package
the install lacks. `AbilityP` and `Adcpack` are outside the transpile
set. External plug-ins wait for the mod specification, which decides what replaces them (code mods,
`../design.md` section 6, data mods, or both) and how stored plug-in names map onto its modules.

Networking. The engine's transport hook is small: `RemotePlayerCommunicationControl.OnSendData(Data, Size, SystemID)` sends
a package and `ReceiveDataPackage` takes one in; `aowSetupEvents` wires both to `GDPlay` (Delphi `TGDPlay`)
(`aowDPlayComp`, 68 call sites in `AoW`, none in the rules). The host supplies a `GDPlay` stand-in
whose `GetConnections` lists the TCP/IP provider alone, as DirectPlay does on any current Windows.
The New Game window then shows "TCP Internet" and hides "IPX LAN" by the original's own logic, as
the native frames show. `Connect` and `CreateSession` return `E_FAIL`, and `ConnectProvider` tells
the player "Network play is not available in this version." through `ShowMessage`, leaving the
window as it was. This holds until `networking.md` puts a socket transport behind the same
component.

The desktop. The original's one `ShellExecute` of the game (Help, third item) opens
`http://www.ageofwonders.com`. The port names that item "Website" and opens
`https://github.com/int19h/open-aow`, the constant `PopupWindows.ProjectWebsiteUrl`
(`deviations.md` section 346). It goes to the host's `IShellService.OpenUrl`, which the desktop
host implements with `SDL_OpenURL`. The port skips the original's switch to windowed mode before
it. The headless host and the frame fixture host record the address and open nothing, and a host
that supplies no shell service refuses the request.

E-mail play. `ims.dpl`'s `TmsSMTP`, `TmsPOP3` and `TmsMessage` components get stand-ins that load
from the form files, pending `../design.md` open question 7. The message stand-in keeps its
recipients, attachments and body as data. Every send fails. The send dialog's automated send
(mode 0 of `PbemPlayerControl.SendEmailGameCallback`) tells the player "Sending games by e-mail
(SMTP) is not available in this version." (`PortText.EmailNotAvailable`, translated as `deviations.md` section 361 says) through `ShowMessage`,
as the networking stand-in does, and asks again for a manual send, as the original does after a
failed send. The original shows the SMTP dialog before that question. The port skips the dialog,
and no game path raises `SmtpEventLog` until open question 7 is decided. Only tests reach the SMTP
dialog, whose send says the same message and shows its failure panel. The manual send (mode 1)
saves the next seat's turn file to `EmailOut` in the user directory, and the game's "saved"
message names the host path of that file. Exit (mode 2) ends the game.

The Check E-mail dialog needs no mail service. It moves the local player's turn files from the
attachment folder to `EmailIn` (`Pop3Dialog.CheckAttachments`). The attachment folder lies inside
the user directory, whose place on each platform section 7 gives. The e-mail settings take the
folder relative to the user directory, such as `Attachments`, or as its full host path, the user
directory followed by `Attachments` (`IFileSystem.UserFolder`). The player sets the mail program
to save turn attachments there. Any other setting, an empty one included, gets one message per
opening of the dialog that names the user directory and says how to set the folder
(`Pop3Dialog.AttachmentFolderText`), and the dialog's label names the folder by its host path.

Check E-mail and the attachment folder on iOS wait for iOS host support.

A move happens whole or not at all. The game skips a file it cannot open for writing, as the
original does (AoWPOP3Dlg.pas:101), reads the file once, stages those bytes in `EmailIn` under
its own `.openaow-incoming` suffix (distinct from `FileBoundary`'s `.openaow-tmp` save
temporary), validates the staged copy, deletes the original and then gives the staged copy its
turn file name. A refused delete removes the staged copy, so the file stays where the mail
program saved it and nothing is listed or counted. A failed rename writes the bytes back to the
original name and removes the staged copy. When that write fails too, the staged copy moves to a
kept name staging never uses (`<file>.kept.asg`, with a free number when that name exists), or
stays at the staged name if that rename also fails, and the game names its place. Check E-mail
skips any later attachment whose staged name already exists, logs and shows both paths once per
dialog opening, and tells the player to move the earlier copy out of `EmailIn`.

Text shown to the player names a file by its host path (`IFileSystem.HostPath`): the place the file
is, else the place a write of it lands. A name the layered service refuses is the user-layer
place of that name. The game's own paths keep the Delphi form inside the game.

## 10. The headless host

`src/Headless` (`testing.md` 3.2) implements `IRtlHost` with a fixed clock, a null display (no
`SdlDisplayController`, `CustomDisplay` not created, `DisplayUpdateFrame` runs with `DC = nil`), a null sound
system registered under `'Galaxy'` that accepts every call, the scripted dialog service, the same
file service with both layers on the run directory, and settings from a JSON given on the command
line. It shares every line of the game and the shim with the desktop host; only the service
implementations differ. Its first-chance handler keeps the TODO, runtime-error and exception
collections and forwards every entry to the run's `openaow.log`. The former separate
`exceptions.log` stream is gone.

## 11. Done measures

- P1: the port starts from the GOG data directory on Windows and Linux, plays `TITLE.IT`, shows the
  title scene, and the frame fixture of the title scene (`graphics.md` section 9) compares equal.
- P2: the input mapping table is covered by a unit test for every virtual key the game tests and
  for the double-click synthesis.
- P3: every setting of section 8 round-trips through the shim's `Registry` with the type the
  transpiled getter expects, and a missing setting yields the default.
- P4: the file service resolves every path literal of the game code (including the 45 most frequent
  path literals surveyed from the source) against the game install tree, case-insensitively, and the current
  directory emulation passes the file dialog's browse sequence.
- P5: all 214 WAV files load and decode, all 24 songs play for five seconds without error, and the
  fade state machine passes a unit test transcribed from `GalSndS.pas`.
- P6: the intro film plays with its sound, its frames equal those of FFmpeg's decoder, and a missing
  or damaged file leads to the title scene. The tests cover the parts with small films made in memory
  and the installed film.

## 12. Open points

1. The Galaxy fade speed unit. Settled by ear against the original (title music fade on game
   start) once the port runs.
2. Settled. The port has its own decoder for the intro film (section 6), so it needs no FFmpeg.
3. Settled. The mouse wheel and the remembered file-dialog sort order are port additions. Section 7 of `ui-layout.md` describes the routing. The original has neither.
4. Mobile input and the zip root are not specified yet beyond the file service's interface.
   `../design.md` open question 10 records what is known: the toolkit's minimum is 640 by 480 and
   it reflows above that, a tap is a left click, tap and hold is a right click, and the one drag
   gesture (multi-unit selection) needs its own gesture or a button. Specified after the desktop
   release.
