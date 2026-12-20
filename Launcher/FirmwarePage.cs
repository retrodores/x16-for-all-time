using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace CommanderX16
{
    // Independent, opt-in backend. Native emulator profiles and the ordinary
    // Emu only / Favorites launch paths do not change.
    internal sealed partial class MainForm
    {
        private static readonly string FirmwareRuntime = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FirmwareRuntime");
        private const string FirmwareRomSha = "b81654cc8c87ed96e3ffc7c8e7c312c9f3b7b870c7bb34de61e61eac931b819a";
        private static readonly string[] FirmwareFiles = {
            "node.exe","firmware_session.mjs","wasm_firmware_bridge.mjs","x16_firmware_node.node",
            "esp_emu.js","esp_emu_bg.wasm","firmware.bin","esp-emu-relay.exe"
        };

        internal static Request PrepareFirmwareSession(string runtime, string rom, string mhz, bool calibrate,
            bool network, bool burst, string initial, bool list, bool validate)
        {
            if (mhz != "2" && mhz != "8") throw new InvalidOperationException("Choose 2 or 8 MHz.");
            if (mhz == "2" && !calibrate)
                throw new InvalidOperationException("At 2 MHz, enable the temporary R49 IEC timing copy. Your ROM is not changed.");
            if (string.IsNullOrWhiteSpace(rom)) throw new InvalidOperationException("Select an official R49 rom.bin.");
            rom = Path.GetFullPath(rom.Trim());
            initial = (initial ?? "").Trim();
            if (list && initial.Length == 0) throw new InvalidOperationException("Enter a location to list, or clear List on startup.");
            if (initial.Length != 0 && (!network || initial.Length > 170 || initial.Any(c=>char.IsControl(c)||c=='"') ||
                !(initial.StartsWith("ML:",StringComparison.OrdinalIgnoreCase) ||
                  initial.StartsWith("http://",StringComparison.OrdinalIgnoreCase) ||
                  initial.StartsWith("https://",StringComparison.OrdinalIgnoreCase))))
                throw new InvalidOperationException("Use a remote HTTP(S) URL or ML: code with network enabled.");
            if (validate)
            {
                foreach (string f in FirmwareFiles)
                    if (!File.Exists(Path.Combine(runtime,f))) throw new FileNotFoundException("Firmware preview component missing: "+f);
                using (var sha = SHA256.Create())
                using (var stream = File.OpenRead(rom))
                    if (!string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),FirmwareRomSha,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("The firmware preview requires the exact official R49 ROM.");
            }
            var args = new List<string> { Path.Combine(runtime,"firmware_session.mjs"), "--rom",rom,"--mhz",mhz,"--scale","2" };
            if (mhz == "2") args.Add("--calibrate-2mhz");
            if (network) args.Add("--network");
            if (burst) args.Add("--burst");
            if (initial.Length != 0) { args.Add("--initial"); args.Add(initial); args.Add("--startup"); args.Add(list?"list":"mount"); }
            return new Request { Action="Launch", Exe=Path.Combine(runtime,"node.exe"),
                Arguments=string.Join(" ",args.Select(Launch.Quote)), WorkingDirectory=runtime };
        }

        private void BuildFirmwarePage(TabPage page)
        {
            var body=PageBody(page);
            AddRow(body,new Label {Text="Actual Meatloaf firmware",Font=new Font("Segoe UI Semibold",17),ForeColor=Navy,AutoSize=true});
            var description=new Label { AutoSize=true, Text="Experimental ESP32-S3 runtime. Native Meatloaf remains available in Emu only and your existing profiles." };
            AddRow(body,description); WrapText(description,body);
            var rom=Entry(); rom.AccessibleName="Official R49 ROM";
            rom.Text=store.Data.FirmwareRom ?? store.Data.Emulators.Where(e=>!string.IsNullOrWhiteSpace(e.Exe)).Select(e=>Path.Combine(Path.GetDirectoryName(Path.GetFullPath(e.Exe)),"rom.bin")).FirstOrDefault(File.Exists)??"";
            AddRow(body,Pair("R49 ROM",rom,Button("Browse…",()=>{
                using(var picker=new OpenFileDialog {Filter="X16 ROM (rom.bin)|rom.bin|All files|*.*",Title="Choose official R49 ROM"})
                    if(picker.ShowDialog(this)==DialogResult.OK) rom.Text=picker.FileName;
            })));
            var mhz=Combo("8","2"); mhz.SelectedItem=store.Data.FirmwareMhz=="2"?"2":"8"; mhz.AccessibleName="X16 MHz";
            var calibrate=new CheckBox {Text="Create temporary R49 IEC timing copy (2 MHz)",AutoSize=true};
            var network=new CheckBox {Text="Enable firmware network (public destinations)",Checked=store.Data.FirmwareNetwork??true,AutoSize=true};
            var burst=new CheckBox {Text="Enable genuine SRQ fast serial adapter",Checked=store.Data.FirmwareBurst??true,AutoSize=true};
            AddRow(body,Pair("CPU clock (MHz)",mhz,calibrate));
            AddRow(body,Flow(network,burst));
            var location=Entry(); location.Text=store.Data.FirmwareInitial??""; location.AccessibleName="Firmware initial URL or ML code";
            var list=new CheckBox {Text="List directory on startup",Checked=store.Data.FirmwareList,AutoSize=true};
            AddRow(body,Pair("Directory URL / ML:",location,Button("X16DEMO64",()=>{network.Checked=true;location.Text="ML:X16DEMO64";})));
            AddRow(body,Flow(list,Button("Copy BASIC commands",()=>{
                Clipboard.SetText("LOAD\"$\",8\nLIST\n");
            })));
            var note=new Label {Text="Device 8 is the firmware drive; device 16 is its network interface. Uses a fresh flash each session. Close and relaunch to reset. Normal BASIC LOAD uses standard IEC; fast serial requires a compatible guest driver.",AutoSize=true};
            AddRow(body,note); WrapText(note,body);
            var start=Button("Start actual firmware");
            var status=new Label {Text="Ready",AutoSize=true,AccessibleName="Firmware session status"};
            AddRow(body,Flow(start,status)); WrapText(status,body);
            var transcript=new TextBox {Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,AccessibleName="Firmware startup and exit log"};
            AddRow(body,transcript,SizeType.Percent,100);
            bool active=false;
            Action refresh=()=>{
                rom.Enabled=mhz.Enabled=network.Enabled=burst.Enabled=!active;
                calibrate.Enabled=!active && (string)mhz.SelectedItem=="2";
                if(!calibrate.Enabled && !active) calibrate.Checked=false;
                location.Enabled=!active && network.Checked;
                list.Enabled=!active && network.Checked && !string.IsNullOrWhiteSpace(location.Text);
                bool installed=FirmwareFiles.All(f=>File.Exists(Path.Combine(FirmwareRuntime,f)));
                start.Enabled=!active && installed && File.Exists(rom.Text) && ((string)mhz.SelectedItem!="2"||calibrate.Checked)
                    && (!list.Checked || list.Enabled);
                if(!active && !installed) status.Text="Firmware runtime not installed by this build.";
                else if(!active && !File.Exists(rom.Text)) status.Text="Choose the official R49 ROM (install R49 in Emulators first).";
            };
            mhz.SelectedIndexChanged+=(s,e)=>refresh(); calibrate.CheckedChanged+=(s,e)=>refresh();
            rom.TextChanged+=(s,e)=>refresh(); network.CheckedChanged+=(s,e)=>refresh(); location.TextChanged+=(s,e)=>refresh(); list.CheckedChanged+=(s,e)=>refresh();
            network.CheckedChanged+=(s,e)=>{if(!network.Checked) list.Checked=false;};
            start.Click+=(s,e)=>{
                Process proc=null;
                try
                {
                    string initial=network.Checked?location.Text:null;
                    var request=PrepareFirmwareSession(FirmwareRuntime,rom.Text,(string)mhz.SelectedItem,calibrate.Checked,network.Checked,burst.Checked,initial,list.Checked,true);
                    store.Save(data=>{ data.FirmwareRom=rom.Text; data.FirmwareMhz=(string)mhz.SelectedItem; data.FirmwareInitial=location.Text;
                        data.FirmwareNetwork=network.Checked; data.FirmwareBurst=burst.Checked; data.FirmwareList=list.Checked; });
                    var child=new Process {StartInfo=new ProcessStartInfo(request.Exe,request.Arguments){
                        WorkingDirectory=request.WorkingDirectory,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}};
                    proc=child;
                    transcript.Clear(); active=true; refresh();
                    status.Text="Booting ESP32 firmware…";
                    SetFirmwareBooting(true);
                    Action<string> append=line=>{
                        if(string.IsNullOrWhiteSpace(line)||IsDisposed||!IsHandleCreated)return;
                        try { BeginInvoke(new Action(()=>{
                            if(IsDisposed)return;
                            if(line.Contains("FIRMWARE-SESSION-READY")) { status.Text="Firmware running — X16 window open"; SetFirmwareBooting(false); }
                            // Avoid filling the UI with UART debug output.
                            if(transcript.TextLength>16000) transcript.Text=transcript.Text.Substring(transcript.TextLength-8000);
                            transcript.AppendText(line+Environment.NewLine);
                        })); } catch(InvalidOperationException){}
                    };
                    child.OutputDataReceived+=(sender,ev)=>append(ev.Data);
                    child.ErrorDataReceived+=(sender,ev)=>append(ev.Data);
                    child.Exited+=(sender,ev)=>{
                        int exit=child.ExitCode;
                        try { if(!IsDisposed && IsHandleCreated) BeginInvoke(new Action(()=>{
                            active=false; SetFirmwareBooting(false); status.Text=exit==0?"Firmware session ended":"Firmware exited (code "+exit+"). See startup log.";refresh();
                        })); } catch(InvalidOperationException) {}
                        finally { child.Dispose(); }
                    };
                    if(!child.Start())throw new IOException("Windows did not start the firmware runtime.");
                    child.BeginOutputReadLine(); child.BeginErrorReadLine(); child.EnableRaisingEvents=true;
                }
                catch(Exception ex){proc?.Dispose();active=false;SetFirmwareBooting(false);refresh();status.Text="Unable to start firmware";LauncherDialogs.Message(this,ex.Message,"Meatloaf firmware");}
            };
            refresh();
        }
    }
}
