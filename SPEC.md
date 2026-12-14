# KeyFlip for Windows — specification

Version 0.1.0. A Windows port of [KeyFlip for macOS](https://github.com/pyJIoH/KeyFlip) (0.4.0):
the same two gestures, the same rules for what text is changed, and the same
replacement strategies, implemented with Windows facilities.

## 1. Purpose

KeyFlip is a small offline tray app that fixes text typed with the wrong
English/Russian keyboard layout and inverts letter case.

| Tap a key by itself | macOS key | Action | Example |
| --- | --- | --- | --- |
| Left or right **Alt**, or left or right **Win** (a setting; Alt by default) | Option | Convert English ↔ Russian and switch the keyboard layout | `ghbdtn` ↔ `привет` |
| **Left Ctrl** | Left Control | Invert each letter's case | `Hello ПРИВЕТ` ↔ `hELLO привет` |
| **Caps Lock** (optional, on by default) | none | Switch the keyboard layout only | English ↔ Russian |

Right Ctrl (the counterpart of right Control) never triggers an action. Of Alt
and the Windows key, only the one chosen as the conversion key does. On a
keyboard that is shared with a Mac, the Windows key is the key that is Option
on the Mac, so choosing Win keeps the gesture on the same physical key on both
systems.

For such a keyboard there is also an optional layer of **Mac shortcuts**
(section 14): Alt works as Command and the Windows key as Option.

### Goals

- Behave like the macOS app wherever Windows allows it.
- No third-party dependencies, no network access, no installer. One `.exe`
  that runs on a stock Windows 10/11 machine.
- Build and test with what Windows ships: the .NET Framework 4.8 C# compiler.
- Never make text worse: every replacement is checked before and, where the
  editor allows it, after; nothing is retried automatically.

### Non-goals

- Languages other than English and Russian; automatic (as-you-type) correction.
- Configurable hotkeys, beyond the choice between Alt and Win for the
  conversion gesture. The Mac shortcuts are one fixed table, on or off.
- Working inside elevated (administrator) windows while KeyFlip itself is not
  elevated, or on the secure desktop (UAC prompts, lock screen).

## 2. Gestures

A gesture is a complete press and release of one trigger key with nothing in
between.

- The key must be pressed while no other modifier (Shift, Ctrl, Alt, Win) is held.
- It must be released within **1.0 s**. Auto-repeat while the key is held is ignored.
- Any other key press, mouse button press, wheel movement, modifier change or
  lock-key press between the press and the release cancels the gesture. So do
  focus changes and a replacement that is still in progress: a tap that
  overlaps a replacement, at its press or at its release, starts no action.
- A gesture is ignored while a mouse button is held (for example Ctrl during a drag).
- After a cancelled gesture, nothing is detected until all modifiers are released.
- Ordinary shortcuts (Alt+Tab, Ctrl+C, Alt+Shift, AltGr combinations) keep working
  and never trigger an action. On layouts with AltGr, right Alt is AltGr and
  does not trigger.

Modifier state is taken from the system at every event instead of being
accumulated, so a key-up that Windows never delivered (UAC prompt, lock screen)
cannot leave the detector stuck.

Only real transitions count: a press of a modifier that is already down
(auto-repeat) and a release of one that is not down are ignored. The latter
matters because Windows sends a release of left Ctrl (scan code `0x21D`)
whenever the keyboard layout changes, which would otherwise look like input in
the middle of KeyFlip's own replacement. The same synthetic left Ctrl is what
Windows adds to AltGr; it changes the modifier state but can never start or
finish a gesture.

**The conversion key: Alt or Win.** Settings offers the choice; Alt is the
default. With Win chosen, a lone tap of either Windows key is the gesture and
Alt is an ordinary key again; with Alt chosen it is the other way round.

**Menus.** Windows activates a window's menu bar when Alt is pressed and
released alone, and opens the Start menu when a Windows key is. When a tap of
the conversion key is accepted, KeyFlip injects an unassigned key (`0xE8`)
from inside the keyboard hook, so that it is handled before the release is.
The release then no longer ends a lone press, and neither menu opens. A tap
that started no action because it overlapped a replacement is masked in the
same way. Holding the key longer than one second still opens the menu, as do
F10 for the menu bar and Ctrl+Esc for the Start menu. While KeyFlip is paused,
and in elevated windows, nothing is masked.

The action starts 40 ms after the release, so the application has processed it.

**Caps Lock as the layout switch.** While this is turned on (the default), a press
of Caps Lock with no modifier held toggles between the two chosen layouts and
does nothing else:

- The press, its auto-repeat and its release are not passed on, so the Caps
  Lock state does not change and no application sees the key. With Shift, Ctrl,
  Alt or Win held, the key is the regular Caps Lock.
- The layout is switched on the press, without the 40 ms delay. No text is
  read or changed, in any kind of window, including password fields and
  terminals.
- A press that lasts **0.5 s** is the regular Caps Lock instead, as on macOS:
  KeyFlip toggles the Caps Lock state with a synthetic key press and selects
  the layout that was active before the press. This happens once per press:
  while the key is still down, at the first auto-repeat after 0.5 s, or at the
  release if no auto-repeat came in time.
- The layout is switched at the press and not at the release, so that a key
  typed right after Caps Lock, even before Caps Lock is released, is already in
  the new layout. The price is that a long press switches the layout and
  switches it back.
- A key-down that follows more than 1.5 s without any Caps Lock event is a new
  press: auto-repeat never pauses that long, so the earlier release was lost
  (lock screen, elevated window).
- Because no application sees the key, it is not treated as input: the tracked
  word is kept (an Alt tap afterwards still converts it), and an action that is
  under way is not cancelled; the switch happens after it.
- It has no effect where KeyFlip receives no input: while paused, and in
  elevated windows. There the key is the regular Caps Lock.

## 3. What text is changed

- Selected text has priority. Otherwise the target is the **last word**: the
  whitespace-delimited text before the caret, including attached punctuation.
- The caret may be separated from the word by up to **8** spaces, but never by a
  tab or a line break. Trailing spaces and the caret position after them are kept.
- A word is at most **256** UTF-16 units. A selection is at most **100,000**.
- After replacing a selection the caret is placed after it; it is not reselected.

Layout conversion:

- It maps physical key positions between the two chosen layouts. It is not
  transliteration. The table is built from the installed layouts over the
  printable main block (scan codes `02–0D`, `10–1B`, `1E–29`, `2B–35`, `56`, `39`),
  unshifted and shifted; the first key that produces a character wins.
- Direction comes from the text: Latin letters → Russian, Cyrillic → English.
  Text with both alphabets is rejected. Text with neither (digits, punctuation)
  follows the active layout.
- Characters outside the table, including emoji, are preserved.
- The keyboard layout is switched to the target layout. In an empty field, or
  when no text can be found, only the layout is toggled and the status says so.

Case inversion uses Unicode simple case mapping per code point, plus the common
expansions (`ß` → `SS`, Latin ligatures). It works on mixed-language text and
is not reversible for characters that expand.

## 4. Replacement strategies

Tried in this order.

1. **A word typed just now.** KeyFlip tracks the characters typed since the last
   caret-moving input. It sends one Backspace per character (word and trailing
   spaces) and types the converted word as Unicode characters, so the result
   does not depend on the layout the application is using. No clipboard, no UI
   Automation: this works in terminals, IDEs and Electron editors.
   If the editor exposes its text, KeyFlip first checks that the text before
   the caret is exactly the tracked word at a word boundary; if not, strategy 2
   is used. An application-made selection after the caret (inline completion in
   an address bar) costs one extra Backspace. After a successful retype the
   buffer holds the new word, so a second tap converts it back.
2. **UI Automation.** For a selection, or a word that was not typed just now.
   KeyFlip reads the focused editor through the UI Automation Text pattern,
   selects the word (a selection is used as is), waits for the editor to confirm
   the selection, pastes the replacement with **Shift+Insert**, and verifies that
   the text before the caret ends with it. For a word, the caret is then moved
   back behind its trailing spaces; if that cannot be confirmed, the conversion
   still counts and the status line says so. An unconfirmed paste is reported
   and never repeated.
3. **Copy and paste.** When the editor does not expose its selection, KeyFlip
   copies with **Ctrl+Insert**, converts, and pastes with **Shift+Insert**. If
   nothing is copied within 400 ms, no text is changed. A single copied line
   ending in a line break is rejected: code editors copy the current line when
   nothing is selected. It is not tried where it cannot help: in terminals,
   when the focused control reports read-only text or is not an editor at all
   (a list, a button, a menu), or when the editor reports a caret with nothing
   selected. A selection gesture made just before the tap (drag, double-click,
   Shift+click, Shift+navigation, Ctrl+A) overrides the last two, because some
   editors expose an empty stand-in for their real text.
4. **Otherwise** only the layout is toggled (Alt), or a status message explains
   that there is nothing to change (left Ctrl).

Ctrl+Insert and Shift+Insert are used instead of Ctrl+C and Ctrl+V because they
have the same meaning in practically every Windows editor and can never send an
interrupt to a console program.

Before injecting anything KeyFlip waits (up to 250 ms) for all physical
modifiers to be released, and it verifies that the foreground window and the
input-activity counter are unchanged. Any real input during a pending action
cancels it before text is touched.

### The typed-word buffer

- Holds the current word (≤ 256 characters) and the spaces typed after it
  (≤ 8), in memory only. It is replaced when the next word starts.
- A key press is recorded only when Ctrl, Alt and Win are up, the active layout
  is one of the two chosen layouts, and the key produces exactly one printable
  character. Backspace removes the last character. Unicode input injected by
  other tools is recorded as typed.
- Anything else clears it: mouse button presses, navigation and editing keys,
  Enter, Tab, Escape, shortcuts, dead keys, input methods, a change of the
  focused window or control, pausing, and any input during a replacement.
  Volume, media and Print Screen keys are ignored.
- It is never filled in classic password controls, and it is cleared when a
  password field is detected. While a browser or Electron application is still
  starting its accessibility support (up to 1.5 s after KeyFlip's first
  contact with it), a tracked word is not retyped until the application can say
  whether the field is a password field.

### Clipboard handling (strategies 2 and 3)

- Before use, every representation that can be read as global memory or as an
  enhanced metafile is saved; afterwards it is restored in the original order.
  If the clipboard holds data but none of it can be saved, or it exceeds
  256 MB, KeyFlip stops before inserting anything.
- After the synthetic copy of strategy 3, the copied text is read first and the
  copy is taken as KeyFlip's own only once the sequence number has stopped
  moving: applications that render their text on request, or that are still
  writing, advance it after the first change.
- A restore that fails because the clipboard is busy is tried again for about
  two seconds.
- A clipboard that changed for any reason other than KeyFlip's own writes is
  never overwritten. Ownership is tracked with the clipboard sequence number,
  read after the clipboard is closed (Windows adds synthesized formats on close).
- Temporary text is tagged `ExcludeClipboardContentFromMonitorProcessing`,
  `CanIncludeInClipboardHistory=0` and `CanUploadToCloudClipboard=0`, so
  clipboard history and cloud sync skip it. Restored content carries the same
  tags to avoid a duplicate history entry.
- After an unverifiable paste (strategy 3) the text stays available for 0.8 s
  before the clipboard is restored. A copy that arrives after KeyFlip stopped
  waiting is undone if it arrives within 0.6 s and no user input happened.
- Not restored: delay-rendered OLE data that cannot be read as memory (embedded
  objects, virtual files) and GDI bitmap handles (the device-independent bitmap
  is restored instead).

## 5. Keyboard layouts

- Candidates are the loaded layouts whose input language is English or Russian.
  The user picks one of each; the defaults are the first of each language. The
  choice is stored by layout handle (`HKL`, 8 hex digits).
- The active layout is that of the thread owning the focused control. A classic
  console window reports the thread of the program running in it, which has no
  layout; there the thread that owns the window's input method window is used.
- Switching posts `WM_INPUTLANGCHANGEREQUEST` to the focused control (then to
  the foreground window) and waits up to 0.5 s for the thread's layout to
  change. A failed switch is reported; converted text is left in place.
- Key translation uses `ToUnicodeEx` with an explicit key state and the
  "do not change keyboard state" flag, so it never disturbs dead-key state.

## 6. Excluded contexts

| Context | Behavior |
| --- | --- |
| Password fields (UI Automation `IsPassword`, or an `Edit` with `ES_PASSWORD`) | No text is read, converted or retyped. An Alt tap only toggles the layout. |
| Terminals (console and terminal window classes and processes, terminal panes of IDEs) | Strategy 1 only. Selected terminal text is usually output. |
| Virtual machines and remote desktops | Only the local layout is toggled; keys would act inside another system. |
| Elevated windows, while KeyFlip is not elevated | Windows does not deliver the input. Nothing happens. |
| Secure desktop | Not reachable. |

The Mac shortcuts have exclusions of their own: section 14.

## 7. Privacy

- No network access. Nothing typed is written to disk or kept as history.
- The sign-in entry stores only the executable path and `--background` in
  the user's Windows startup list. KeyFlip records once per account that
  it has initialized this option.
- Windows delivers every key press to a low-level keyboard hook, including in
  password fields that KeyFlip cannot recognize (for example a console password
  prompt). Such characters can sit in the in-memory word buffer until the next
  clearing event; they are never stored or sent anywhere.
- Editor text is read only when an action is requested.
- UI Automation queries make Chromium-based applications enable their
  accessibility support.
- The clipboard is used only by strategies 2 and 3, as described above. A copy
  made by strategy 3 is written by the application itself and can appear in
  clipboard history.
- With Mac shortcuts on, KeyFlip reads, each time another window comes to the
  front: the name of the executable that owns it, its window class, and
  whether that process is elevated; and, when a shortcut is pressed in a folder
  window or on the desktop, the window class of the focused control and
  whether a text caret is showing. This selects the shortcuts that apply. It
  is kept in memory for the window in front only, and never stored or sent.
  The shortcuts read no text and use no clipboard.

## 8. User interface

- **Tray icon** (grey while paused). Tooltip and menu show the status line.
  Menu: title, gesture hint, status, Pause/Resume, Mac shortcuts (a check
  mark), Settings…, Quit. A left click opens Settings.
- **Settings window**: active/paused badge, the two gestures with examples,
  English and Russian layout pickers with Refresh and a link to Windows language
  settings, the conversion key (Alt or Win), "Caps Lock only switches the
  layout", "Mac shortcuts" with the programs to leave alone,
  "Start KeyFlip when I sign in to Windows" at the top of the window, a
  "Test conversion" group (pick a window,
  then run either action in it through the normal pipeline), the last detected
  gesture, the active layout, the status line, Pause/Resume, Quit KeyFlip and
  Close to tray. On short displays the window scrolls.
- Running `KeyFlip.exe` or `KeyFlip.exe --settings` opens **KeyFlip Settings**.
  A second launch asks the existing instance to show or restore its one
  window, even during startup. Closing it with X, Esc or Close to tray leaves
  the engine and tray icon running.
- `KeyFlip.exe --background` starts in the tray with Settings closed. If
  KeyFlip is already running, the command leaves it as it is.
- Failures play the system default sound and set the status line.
- Stored state (`HKCU\Software\KeyFlip`): the two layout ids, the conversion
  key, the Caps Lock choice, the Mac shortcuts choice (`MacShortcuts`, on only
  when `1`) with its excluded programs (`ProgramsWithoutMacShortcuts`).
  Pause is not persisted.
- Start at sign-in is on by default for new users. The first launch writes
  `"<executable path>" --background` to the `KeyFlip` string value under
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` if the value is absent.
  On upgrade, the old `HasOpened` flag preserves a missing entry as off.
  An older quoted path for this same executable gains `--background`.
  Initialization leaves other commands alone.
- `StartupInitialized` under `HKCU\Software\KeyFlip` marks this one-time
  setup as complete. Subsequent launches respect the Run value, including
  its removal. Checking the box writes the command immediately. Clearing
  it removes this copy's entry. Errors appear beside the checkbox.
  Diagnostics, quit and second launches skip initialization.
- `KeyFlip.exe --diagnose` prints the version, elevation, the candidate
  layouts and the active layout as JSON. It prints no editor text.
- `KeyFlip.exe --quit` asks the running copy to exit.

## 9. Architecture

Pure logic lives in `KeyFlip.Core` and has no Windows dependencies. The
executable owns platform integration and the UI.

| Component | Responsibility |
| --- | --- |
| `Core/LaunchCommand.cs` | Launch modes, sign-in command and recognition of older entries |
| `Core/TapDetector.cs` | Modifier press/release state machine; cancellation and timing |
| `Core/CapsLockGesture.cs` | Caps Lock as the layout switch: press, auto-repeat, long press, lost release |
| `Core/MacShortcuts.cs` | The table of Mac shortcuts: what a key with Command and Option held becomes, per kind of program |
| `Core/KeyRemapper.cs` | Applies that table one keyboard event at a time: which events are swallowed, which synthetic ones are sent, which keys are hidden from or lent to the system |
| `Core/WordAtCaret.cs` | Bounded word lookup with UTF-16 ranges |
| `Core/TypedWordBuffer.cs` | In-memory current word; matching against editor text; copied-line detection |
| `Core/Transforms.cs` | Case inversion, alphabet detection, character mapping |
| `Core/KeyMap.cs` | Main-block scan codes; conversion table from two layouts |
| `Core/ClipboardLease.cs` | Save, stage, claim and restore over an abstract clipboard |
| `InputMonitor.cs` | Low-level keyboard and mouse hooks, foreground-change and desktop-switch hooks, on their own thread; runs the remapper |
| `KeySender.cs` | Tagged synthetic input: Backspace, Unicode typing, Ctrl+Insert, Shift+Insert, menu mask, the remapper's key events |
| `ShortcutContext.cs` | What the remapper asks about the window in front: kind of program, exclusion, elevation, focus in a list of files |
| `WindowCommands.cs` | The Mac shortcuts that are not key presses: next and previous window of a program, minimize, lock |
| `Layouts.cs` | Layout enumeration and names, key translation, switching |
| `TextAccess.cs` | UI Automation: focused editor, selection, word before the caret, verification |
| `WinClipboard.cs` | Win32 clipboard behind the `IClipboard` interface |
| `TextReplacement.cs` | Retype, verified paste, copy-and-paste |
| `Engine.cs` | Coordinates input, strategies, status; the counterpart of `AppModel` |
| `AppCategories.cs` | Terminals and key-forwarding applications; the kinds of program the Mac shortcuts distinguish |
| `Settings.cs` | Registry-backed settings and start at sign-in |
| `Native.cs` | Win32 declarations |
| `AppIcon.cs` | The keycap icon, drawn at any size; also used by the build to write the `.ico` |
| `TrayApp.cs`, `SettingsForm.cs`, `Program.cs` | Tray icon, settings window, single-instance launch and control commands |

Threads:

- **Input thread.** Owns the hooks and a message loop. A callback only updates
  the detector and the word buffer under a lock and queues an action; the menu
  mask and the key events of the Mac shortcuts are the only things sent from
  here. It never blocks and never waits for another process: Windows silently
  removes a low-level hook whose callback is slow.
- **Action thread.** Runs one action at a time: UI Automation, clipboard,
  synthetic input, waiting, and the window commands of the Mac shortcuts.
  Blocking here cannot delay input.
- **UI thread.** Tray icon and settings. A one-second timer refreshes the
  active layout name and reinstalls the hooks if the system reports input that
  the hooks did not see for more than two seconds.

Synthetic events carry a tag in `dwExtraInfo`; the hooks ignore tagged events.
An activity counter is incremented for every real input event; pending work
compares it with the value it started with.

## 10. Differences from the macOS app

| Topic | macOS | Windows |
| --- | --- | --- |
| Trigger keys | Option, left Control | Alt or Win (a setting; Win is where Option is on a keyboard shared with a Mac), left Ctrl |
| Permissions | Accessibility, Input Monitoring | None. Elevated windows need an elevated KeyFlip. |
| Lone trigger key side effect | None | Alt opens the menu bar and Win the Start menu; masked with key `0xE8` |
| Text access | Accessibility (AX) with UTF-16 offsets | UI Automation text ranges; offsets are not available, so ranges are verified by their text |
| Copy / paste keys | Command-C / Command-V | Ctrl+Insert / Shift+Insert |
| Retyped characters | Unicode string on a key event, with the key code | `KEYEVENTF_UNICODE` input; no key code can be attached |
| Clipboard ownership | Change count, "exactly one change" | Sequence number plus "no user input since" (one copy changes the number several times) |
| Clipboard history | Third-party only | Built in; temporary text is tagged to stay out of it |
| Password fields | Secure Input stops key delivery | Detected through UI Automation and `ES_PASSWORD`; see Privacy |
| Electron editors | `AXManualAccessibility` is set on activation | Accessibility starts on the first query; KeyFlip retries for up to 1.5 s after the first contact with such a process |
| Visual Studio Code's editor | Text is exposed once accessibility is on | Text is exposed only in screen reader mode; otherwise typed words (strategy 1) and selections (strategy 3) work, a word typed earlier does not |
| Copy fallback | Tried whenever the selection is not exposed | Also skipped on read-only text and non-editor controls |
| Empty stand-in editors | Not handled | Selection gesture enables the copy strategy |
| Case expansion | Full Unicode | Simple mapping plus a short expansion table |
| Settings store | UserDefaults | Registry |
| Launch at login | SMAppService | Enabled by default for new users via a per-user `Run` value with `--background`. A manual launch opens Settings. |
| Caps Lock | A macOS setting: a tap switches the input source, a long press is Caps Lock | The same, done by KeyFlip (optional). The layout switches at the press, not at the release, and is put back after a long press |
| Mac shortcuts | The system's own; the app has nothing to do | An optional layer that rewrites keys (section 14). The Windows app has no counterpart setting to keep in step with |

## 11. Build, tests, tooling

- Language level C# 5, target .NET Framework 4.8, compiled with the in-box
  `csc.exe`. No project files, packages or SDK.
- `scripts\build.cmd` → `dist\KeyFlip.exe` (icon generated at build time by
  `tools\MakeIcon.cs`, manifest with system DPI awareness and `asInvoker`).
  The settings window scales its own layout from the display DPI.
- `scripts\test.cmd` → builds and runs `dist\KeyFlip.Tests.exe`: a
  dependency-free runner for the core scenarios; non-zero exit on failure.
- `scripts\check-platform.cmd [--with-layouts]` → desktop checks that post no
  input and do not touch the user's clipboard: synthetic event construction,
  the real clipboard implementation inside a private window station, UI
  Automation range logic against its own unfocused edit controls, the Settings
  checkbox using a temporary registry key, and (with the
  flag) conversion with the installed layouts.
- `scripts\test.cmd --e2e` → optional end-to-end check in its own window:
  classic edit controls, a rich edit control, a password field, and a control
  that exposes no text; then the Mac shortcuts, including a second window and
  clicks. It takes the keyboard focus for about a minute, injects key presses
  and clicks only while its window is in the foreground, puts the mouse
  pointer back, uses the real clipboard (and checks that it is restored), and
  toggles the layout an even number of times.
- `dist\KeyFlip.Tests.exe --external <window title> <script file>` → the
  same pipeline in another application's window, driven by a script of key
  presses and expectations (`tests\external`). Keys are pressed only while
  that window is in the foreground. With `--installed`, no engine is started
  and the keys go through the running copy of KeyFlip.
- `dist\KeyFlip.Tests.exe --render-settings <file.png>` draws the settings
  window without showing it.
- CI (GitHub Actions, `windows-latest`): build and core tests.

## 12. Acceptance

The automated suites pass, and the manual checklist in `docs/TESTING.md`
passes in a native editor (Notepad), a browser field, an Electron editor, and
a terminal. In particular:

1. `ghbdtn` + Alt → `привет`, Russian layout active; Alt again → `ghbdtn`, English.
2. Left Ctrl twice → `GHBDTN`, then `ghbdtn`.
3. A selection inside a sentence is converted alone; the caret ends after it.
4. `first ghbdtn ` + Alt → `first привет `, caret after the space.
5. Alt+Tab, Ctrl+C, Alt+Shift, right Ctrl, Win, and Alt held over one second
   do nothing on release. A lone Alt tap does not open the menu bar.
6. The clipboard holds what it held before, and clipboard history has no
   temporary entry from strategy 2.
7. Typing, clicking or switching windows during a pending action stops it.
8. Password fields are left alone.
9. A tap of Caps Lock switches the layout, changes no text and does not turn
   capital letters on; holding it for half a second, or Shift+Caps Lock, is
   the regular Caps Lock and leaves the layout as it was.
10. With Win as the conversion key: `ghbdtn` + Win → `привет` and the Start
    menu stays closed; Win+E and Win held over one second work as in Windows;
    a lone Alt tap converts nothing.
11. With Mac shortcuts on: Alt+C and Alt+V copy and paste; Alt+← and Alt+→ go
    to the start and the end of the line and Win+← and Win+→ move by word,
    with Shift selecting; Alt+Tab switches programs; Alt+` goes to the next
    window of the same program; a lone Alt opens no menu and a lone Win opens
    the Start menu (unless Win is the conversion key); taps still convert; and
    no modifier key is left down afterwards. With it off, nothing of this
    happens.

## 13. Known limitations and open risks

- A quick Alt tap no longer opens the menu bar or Office key tips.
- With Win as the conversion key, a quick tap of a Windows key no longer opens
  the Start menu; a longer press, Ctrl+Esc or the mouse does. Other programs
  that react to a lone Windows key see an extra, unassigned key during the tap.
- While Caps Lock switches the layout, other programs that use Caps Lock alone as
  a hotkey no longer receive it. A press of half a second or more is
  taken as the regular Caps Lock, however it was meant.
- UI Automation fidelity varies. Editors that expose text that differs from
  what is on screen can defeat strategy 2; verification limits the damage to an
  error message. JetBrains IDEs, Office and Google Docs must be checked by
  hand (see `docs/TESTING.md`).
- Editors that expose no text (Visual Studio Code outside screen reader mode,
  terminals) only get a word that was typed just now, or a selection where
  selections can be copied.
- Chromium-based applications may react to accessibility queries (for example
  an editor offering a screen-reader mode).
- A tracked word is trusted when the editor shows no word before the caret,
  because editors that expose a stand-in instead of their text look the same
  (the macOS app does the same). A page that moves the focus to another field
  of the same window while a word is being typed can therefore have that word
  retyped into the new field.
- Applications that ignore `VK_PACKET` Unicode input cannot be retyped into.
- Strategy 3 can leave an entry in clipboard history and cannot confirm its paste.
- Where UI Automation gives no answer and nothing was typed, an Alt tap waits
  0.4 s for a copy before it switches the layout.
- Ctrl is used far more on Windows than Control is on macOS. Pressing left
  Ctrl and releasing it without using it inverts the case of the last word.
- The Mac shortcuts have costs and limits of their own: section 14.

## 14. Mac shortcuts

Optional and off by default. Meant for a keyboard that is shared with a Mac,
on which Alt is where Command is and the Windows key is where Option is.
While it is on, KeyFlip rewrites shortcuts inside the keyboard hook so that
the same physical keys do on Windows what they do on macOS. Below, **Command**
is either Alt key, **Option** is either Windows key, and Ctrl is Control.

### The table (`Core/MacShortcuts.cs`)

Keys fall into three classes. *Plain* keys are letters, digits, punctuation,
the navigation and editing keys, Enter and Space. *System* keys are Tab, Esc,
Print Screen, the menu key, the function keys and the numeric keypad. Every
other key (media keys, lock keys) is never touched.

- **General rule.** Command with a plain key is Ctrl with that key. Shift is
  kept. Command+Option is Ctrl+Alt.
- With a system key, Command stays Alt: Alt+Tab, Alt+F4, Alt+Esc, Alt codes.
- With Ctrl held as well, nothing changes (Ctrl+Alt+key), except for
  Ctrl+Command+F, Q and Space.
- Option alone changes only the keys listed below; Win+letter, Win+digit and
  the rest stay Windows shortcuts, and a lone press still opens the Start menu.
- Command+click is Ctrl+click (Shift kept; with Option, Ctrl+Alt+click).

| Keys | Windows receives |
| --- | --- |
| Command+Q | Alt+F4; on the desktop and the taskbar, nothing |
| Command+Space | Win+S |
| Command+Tab, with or without Shift | The same, with a real Alt; until Alt is released every key is passed unchanged, for the arrows of the task switcher |
| Command+`, Command+Shift+` | Nothing; the next or previous window of the program comes forward |
| Command+M, Command+H | Nothing; the window is minimized |
| Command+Shift+3 | Win+PrtSc |
| Command+Shift+4, Command+Shift+5 | Win+Shift+S |
| Command+Shift+Z | Ctrl+Y (JetBrains: Ctrl+Shift+Z, by the general rule) |
| Command+G, Command+Shift+G | F3, Shift+F3 (Office: Shift+F4, Ctrl+Shift+F4) |
| Command+[ and ] | Browsers, folder windows: Alt+←, Alt+→. JetBrains: Ctrl+Alt+←, →. Elsewhere the general rule |
| Command+Shift+[ and ], Command+Option+← and → | Ctrl+Shift+Tab, Ctrl+Tab. Code editors: Ctrl+PageUp, Ctrl+PageDown. JetBrains: Alt+←, Alt+→ for the brackets; the arrows follow the general rule |
| Command+← and → | Home, End; Shift kept |
| Command+↑ and ↓ | Ctrl+Home, Ctrl+End; Shift kept. Terminals: Ctrl+Shift+Home, Ctrl+Shift+End. A list of files: Alt+↑, and Enter |
| Command+Backspace | Shift+Home, then Backspace. A list of files: Delete. JetBrains: Ctrl+Y. Terminals: Ctrl+Home |
| Command+Delete | Shift+End, then Delete. Terminals: Ctrl+End |
| Command+Option+Esc | Ctrl+Shift+Esc |
| Command+Option+Space | Unchanged |
| Ctrl+Command+F | F11 |
| Ctrl+Command+Q | Nothing; the workstation is locked |
| Ctrl+Command+Space | Win+. |
| Option+← and → | Ctrl+←, Ctrl+→; Shift kept |
| Option+↑ and ↓ | Ctrl+↑, Ctrl+↓; Shift kept. Code editors: Alt+↑, Alt+↓. JetBrains: Ctrl+W and Ctrl+Shift+W, with Shift Alt+Shift+↑ and ↓ |
| Option+Backspace, Option+Delete | Ctrl+Backspace, Ctrl+Delete |
| Option+Enter | JetBrains: Alt+Enter. Elsewhere unchanged |
| Ctrl+Option+arrows | Win+arrows; Shift kept |

More per kind of program: a list of files, Command+I → Alt+Enter and
Command+O → Enter; browsers, Command+Y → Ctrl+H, Command+Option+I, J, C →
Ctrl+Shift+I, J, C and Command+Option+U → Ctrl+U; JetBrains, Command+O and
Command+Shift+O → Ctrl+N and Ctrl+Shift+N, Command+L → Ctrl+G, Command+, →
Ctrl+Alt+S, Command+digit → Alt+digit; terminals, Command+letter →
Ctrl+Shift+letter and Command+1…9 → Ctrl+Alt+1…9.

**Kinds of program.** Decided from the executable name and the window class
of the window in front (`AppCategories.KindOf`): terminal (a console or
terminal window class, or a terminal emulator; a shell showing a window of its
own is not one), browser, code editor (Visual Studio Code and its relatives),
JetBrains IDE, Office, folder window (`explorer` with `CabinetWClass` or
`ExploreWClass`), desktop (`explorer` with `Progman`, `WorkerW` or a taskbar
class). The file rules of folder windows and the desktop apply only while the
focused control is a list or a tree (`DirectUIHWND`, `SysListView32`,
`SysTreeView32`) and no text caret is showing; when in doubt the text rules
apply, because deleting text is the smaller mistake.

### How keys are rewritten (`Core/KeyRemapper.cs`)

- The press of Alt is swallowed. Alt is then **hidden**: held, but up as far
  as the system knows, so nothing in Windows reacts to it and its release
  cannot open a menu. The tap detector is told about physical keys, so a lone
  tap still converts.
- The Windows key is passed on as always. It is hidden only when an Option
  shortcut is used: a synthetic release is sent, preceded by a press of the
  unassigned key `0xE8` so that the Start menu stays closed.
- When a shortcut becomes the same key with other modifiers (Alt+C → Ctrl+C),
  the missing modifiers are pressed synthetically (**lent**), the key itself
  is passed on, auto-repeat included, and the lent modifiers are released when
  the key goes up, or when Command and Option are released before it.
- When it becomes another key (Alt+← → Home), the key and its release are
  swallowed and a complete press of the replacement is sent. Modifiers that
  the replacement must not contain are released for it and pressed again
  afterwards (Shift in Alt+Shift+Z → Ctrl+Y).
- Where a real Alt is wanted (Alt+Tab, Alt+F4, Ctrl+Alt+key), the hidden key
  itself is given back to the system; it stays visible until another shortcut
  needs it gone or it is released. The same goes for a hidden Windows key
  (Win+E after Win+←, in one hold).
- Modifiers are released before others are pressed, and a press of `0xE8` is
  sent before the release of Shift, Ctrl or Alt, and after modifiers that are
  pressed for a click or pressed again after a shortcut, wherever Windows
  would otherwise see Ctrl+Shift or Alt+Shift pressed and released with no key
  in between: that is the shortcut that changes the input language.
- AltGr is left alone: the left Ctrl with scan code `0x21D` that Windows sends
  before right Alt marks it.
- Synthetic events are sent from inside the hook, and Windows handles them
  before the event the hook is looking at. They carry KeyFlip's tag.
- The engine is told what is physically held. A key passed on with other
  modifiers is reported with the modifiers the application receives, so that
  Alt+A counts as the select-all gesture; a replaced key is reported as it was
  pressed, with Alt or Win held, which clears the tracked word.

**Never trusting memory.** The state of the modifier keys as Windows reports
it is read at every event. The remapper remembers only the hidden and the
lent keys, and corrects both from the system's state each time: a lent key
that is up is no longer lent, a hidden key that is down is no longer hidden.

**Lost releases.** A hidden Alt whose release never arrives would turn typing
into shortcuts. Lent keys are released and hidden keys forgotten when a window
that runs as administrator, or whose elevation cannot be read, comes to the
front; when the desktop is switched (UAC prompt, lock screen); when the
session is locked, unlocked or switched, and when the computer resumes; when
the hooks are reinstalled; when the option is turned off or KeyFlip is paused.
A synthetic release that Windows refuses is sent again at the next event.
Beyond that, at a key press a hidden Alt or Win is taken as released after
10 s without any keyboard event, or after 1.5 s if it was the last key pressed
and this keyboard has shown that it auto-repeats modifier keys. Mouse clicks
never expire it: files are picked one by one with Command held all along.

**Window commands (`WindowCommands.cs`)**, on the action thread. *Next
window*: among the visible, not minimized top-level windows of the same
process and window class, the one furthest back comes forward, so that
repeating the shortcut goes through all of them; *previous window* sends the
one in front to the back and brings the next one forward. *Minimize* posts
`WM_SYSCOMMAND`/`SC_MINIMIZE`, as the title bar button does, to the window in
front or to the owner of a dialog, and only if it has a minimize button.
*Lock* calls `LockWorkStation`.

### Where it does not apply

- Elevated windows while KeyFlip is not elevated: no input is delivered.
- Remote desktops and virtual machines (the key-forwarding list of section 6)
  and the programs the user listed, by executable name. There every key is
  passed on exactly as pressed.
- While KeyFlip is paused.

### Costs and limits

- Alt no longer opens menus or presses access keys; F10 still activates the
  menu bar. Alt+Space no longer opens the window menu.
- Alt+← and Alt+→ are no longer Back and Forward (Command+[ and ] are).
- Win+arrows no longer snap windows (Ctrl+Win+arrows do), so Ctrl+Win+← and →
  no longer switch virtual desktops.
- Alt+Shift no longer changes the input language: Windows never sees Alt.
- A terminal inside a code editor or an IDE cannot be told from the editor:
  Command+C there is Ctrl+C.
- Programs are recognized by a fixed list of executable names. An unlisted
  browser or terminal gets the general rules.
- Programs that read the keyboard below the level of Windows messages (some
  games) see the synthetic events or the physical keys; exclude them.
- Another program that rewrites the same keys (PowerToys Keyboard Manager,
  AutoHotkey) conflicts with this layer.
- Ctrl+Alt+Delete and Win+L are handled by Windows below the hook and work
  as always; this has not been verified by a test.
