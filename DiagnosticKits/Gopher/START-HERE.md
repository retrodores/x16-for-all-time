# X16 Gopher hardware follow-up

This kit contains the updated browser, the matching x16net library, a restartable timing diagnostic, and the Perl fixture server. Keep the server script with its matching `fixture.json`. If using the launcher server, select the fixture version bundled with these PRGs. Use the 8 MHz X16 with the TexElec serial card and ZiModem already connected to Wi-Fi.

## Start the fixture on Windows

Extract the ZIP to a new folder and open CMD there. Run one of these commands and leave CMD open.

| Test | CMD command |
|---|---|
| Emulator on the same PC | `perl gopher_diag_fixture.pl --bind 127.0.0.1 --port 0` |
| Physical X16 over the LAN | `perl gopher_diag_fixture.pl --bind 192.168.0.238 --port 0` |

For a physical X16, replace the example address with the IPv4 address of the PC's active Ethernet or Wi-Fi adapter. Windows picks an available port. Keep the IP and port printed by Perl.

Keep `GOPHER.PRG`, `GTIMING.PRG` and `x16net.bin` together. Copy them into a fresh directory on the physical X16's SD card, or leave them in the extracted folder for the emulator. In X16 For All Time, use **Run once…** on each extracted PRG. Choose R49 with the Serial/Network overlay, turn on **Enable serial card**, and leave the SD image unset to keep the logs beside the PRGs.

## Run the timing passes

Launch `GTIMING.PRG`. On a physical X16, use these commands from the SD directory.

```basic
LOAD"GTIMING.PRG",8
RUN
```

Enter the IP address and the port at the separate prompts. If `FIXTURE.CFG` is present, the prompts show its address and port as defaults. Press Enter to accept each displayed default, or type a new value. Esc cancels setup.

The twelve passes use the same 4,867-byte page with checksum 33,302. Each timing runs three times.

| Selector | Gap after first 185 bytes | Wait before server disconnect |
|---|---:|---:|
| `/timing-fast` | 0 ms | 0 ms |
| `/timing-close` | 0 ms | 750 ms |
| `/timing-gap` | 750 ms | 0 ms |
| `/timing-gap-close` | 750 ms | 750 ms |

The diagnostic waits for the server to close and saves the outcome of each pass to `TIMING.LOG`. If it freezes or you press Esc, relaunch in the same directory to resume. The journal skips a pass after two interruptions.

If a journal already exists, the program shows its progress and asks if you
want to overwrite it. Press **Y** to start fresh, or **N** / **Enter** to
resume. A completed run exits if you decline. The program checks the fixture
before changing the existing journal. A browser session appends when you
decline to overwrite.

## Compare raw TCP with the modem's AT&G command

For an emulator run in the launcher, open **Servers**, choose the bundled
Gopher kit, select **GCOMPARE.PRG**, and run the diagnostic. The launcher
starts the fixture listener, writes its endpoint to `FIXTURE.CFG`, and
launches the PRG in the output folder. For a physical X16, copy the matched
PRGs, `x16net.bin`, and `FIXTURE.CFG` to the same SD directory. Use the PC's
LAN IPv4 address in the config for physical hardware.

GCOMPARE uses a valid `@host:port` line in `FIXTURE.CFG` automatically.
If the file is missing, unreadable, or invalid, enter the fixture's IP
address or hostname and its TCP port at the prompts. If the fixture check
fails, press **Enter** or **R** to retry, **E** to edit the endpoint, or
**Esc** to quit. The program keeps your existing journal until a fixture
check succeeds.

For GDIAG, an `@host:port` line selects the local comparison suite.
GDIAG can run the live-site suite without that config file.
For a fresh comparison, use a new output folder or copy the old journal
elsewhere and choose **Y** at the overwrite prompt.

The emulator comparison should report **9 recorded, 9 passed**. After
the fixture probe, the transcript should show `/menu`, `/next`, `/gap`,
and `/after-gap` for raw TCP, followed by the same four selectors and a
final `/gap` for AT&G. The listener expects the leading slash on each.
Collect `COMPARE.LOG` or `GDIAG.LOG` with the server transcript.
Use `python gopher_diag_decode.py COMPARE.LOG` from a folder containing the
decoder, the matching Python fixture, and `fixture.json`.

## Try the browser

```basic
LOAD"GOPHER.PRG",8
RUN
```

1. In X16 For All Time, start the listener in **Servers**, select **GOPHER.PRG**, and click **Run diagnostic**. At the IP address or hostname prompt, enter the fixture IP. Enter the printed port at the TCP port prompt. At the selector prompt, type `/lab`.
2. Press Enter on **Replay the short response**. The server sends exactly 4,476 bytes. Check for a magenta incomplete-response message and confirm the same link is still selected.
3. Press **D**. Use the arrow keys and Enter to open **Technical details** and **Save report to GOPHER.LOG**. The report should show `/cut` as the attempted selector, `/lab` as the displayed selector, and 4,476 bytes received with no final dot. Press Esc to return to the same selected link or use **Retry request** from the menu.
4. Press Down and Enter on **Open the full response**. If it loads, press **B** to return to the two-link menu. The real hardware may still truncate the fast response. If this happens, the browser should stay on the menu and respond to keys.
5. Press **G** to try your usual Floodgap weather and SDF recent-pages links. Enter the hostname, then the port and selector. Press Enter at the port prompt to use the displayed default. Enter at the selector prompt opens the root menu.

In X16 For All Time, right-click the GOPHER entry in **History** and choose **Open run folder** to find `GOPHER.LOG`. For a support report, include that file and the listener transcript. If the browser freezes, include the last message visible on the X16.
