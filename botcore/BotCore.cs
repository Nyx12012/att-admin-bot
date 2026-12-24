using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Alta.Console;
using MelonLoader;

[assembly: MelonInfo(typeof(BotCore.Entry), "BotCore", BotCore.Entry.Version, "ATT Admin Bot")]
[assembly: MelonGame(null, null)]
[assembly: RuntimeCompatibility(WrapNonExceptionThrows = true)]

namespace BotCore
{
    public class Entry : MelonMod
    {
        public const string Version = "1.12.0";

        bool _registered, _room;
        float _roomQuietUntil, _moveQuietUntil, _invQuietUntil, _wlQuietUntil;
        float _quietUntil;

        public override void OnInitializeMelon()
        {
            MelonEvents.OnApplicationLateStart.Subscribe(Boot, 0, false);
        }

        void Boot()
        {
            MelonLogger.Instance log = LoggerInstance;
            try
            {
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (a == typeof(Entry).Assembly || a.GetName().Name != "BotCore") continue;
                    log.Error("An old BotCore.dll is in the Mods folder next to BotCore.Server.dll. Delete Mods\\BotCore.dll and restart the server. BotCore.Server stays off until then.");
                    return;
                }
                string modsDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                string userData = Path.Combine(Directory.GetParent(modsDir).FullName, "UserData");
                BotCoreCommands.Sweep.ProtectFilePath = Path.Combine(Path.Combine(userData, "BotCore"), "sweep-protect.txt");

                RecordLaunch(userData, log);
                Resolver.Apply(log);
                Autostart.Run(userData, log);

                int count = RegisterCommands();
                _registered = count > 0;
                if (count == 0)
                {
                    log.Error("BotCore " + Version + ": the console did not accept the botcore module, no commands ready");
                    return;
                }
                log.Msg("BotCore " + Version + ": " + count + " commands ready");
                TabletHost.Start(userData, log);
                RoomGuard.Start(userData, log);
                Mover.Start(HarmonyInstance, log);
                PlotGuard.Start(userData, HarmonyInstance, log);
                IconRelay.Start(userData, log);
                ShowRelay.Start(log);
                InvBackups.Start(userData, log);
                JoinGuard.Start(userData, log);
                _room = true;
            }
            catch (Exception e)
            {
                log.Error("BotCore " + Version + " failed to start: " + e);
            }
        }

        static void RecordLaunch(string userData, MelonLogger.Instance log)
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                if (Array.IndexOf(args, "/start_server") < 0) return;
                string dir = Path.Combine(userData, "BotCore");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "server-start.txt");
                List<string> lines = new List<string>();
                Process self = Process.GetCurrentProcess();
                lines.Add(self.Id.ToString());
                lines.Add(self.MainModule.FileName);
                lines.Add(Environment.CurrentDirectory);
                for (int i = 1; i < args.Length; i++) lines.Add(args[i]);
                File.WriteAllLines(file, lines.ToArray());
                BotCoreCommands.LaunchFile = file;
            }
            catch (Exception e)
            {
                log.Warning("BotCore could not record how this server was started, so /boot needs SERVER_START: " + e.Message);
            }
        }

        static int RegisterCommands()
        {
            Assembly asm = typeof(Entry).Assembly;
            CommandService.CommandCollection.Collect(asm);
            foreach (Alta.Console.Module m in CommandService.CommandCollection.Modules)
            {
                if (m.Assembly == asm && m.Name == "botcore") return CountCommands(m);
            }
            return 0;
        }

        static int CountCommands(Alta.Console.Module m)
        {
            int n = m.Commands.Count;
            foreach (Alta.Console.Module sub in m.Submodules) n += CountCommands(sub);
            return n;
        }

        public override void OnUpdate()
        {
            if (_room)
            {
                try { Mover.Tick(); }
                catch (Exception e)
                {
                    if (UnityEngine.Time.realtimeSinceStartup >= _moveQuietUntil)
                    {
                        _moveQuietUntil = UnityEngine.Time.realtimeSinceStartup + 60f;
                        LoggerInstance.Error("The server move hold failed a frame: " + e);
                    }
                }
                try { ShowRelay.Tick(); }
                catch (Exception e)
                {
                    if (UnityEngine.Time.realtimeSinceStartup >= _moveQuietUntil)
                    {
                        _moveQuietUntil = UnityEngine.Time.realtimeSinceStartup + 60f;
                        LoggerInstance.Error("The ping follow failed a frame: " + e);
                    }
                }
                try { PlotGuard.Tick(); }
                catch (Exception e)
                {
                    if (UnityEngine.Time.realtimeSinceStartup >= _moveQuietUntil)
                    {
                        _moveQuietUntil = UnityEngine.Time.realtimeSinceStartup + 60f;
                        LoggerInstance.Error("The plot fence failed a frame: " + e);
                    }
                }
                try { RoomGuard.Tick(); }
                catch (Exception e)
                {
                    if (UnityEngine.Time.realtimeSinceStartup >= _roomQuietUntil)
                    {
                        _roomQuietUntil = UnityEngine.Time.realtimeSinceStartup + 60f;
                        LoggerInstance.Error("The control room guard failed a frame: " + e);
                    }
                }
                try { JoinGuard.Tick(); }
                catch (Exception e)
                {
                    if (UnityEngine.Time.realtimeSinceStartup >= _wlQuietUntil)
                    {
                        _wlQuietUntil = UnityEngine.Time.realtimeSinceStartup + 60f;
                        LoggerInstance.Error("The whitelist failed a frame: " + e);
                    }
                }
                try { InvBackups.Tick(); }
                catch (Exception e)
                {
                    if (UnityEngine.Time.realtimeSinceStartup >= _invQuietUntil)
                    {
                        _invQuietUntil = UnityEngine.Time.realtimeSinceStartup + 60f;
                        LoggerInstance.Error("The inventory backups failed a frame: " + e);
                    }
                }
            }
            if (!TabletHost.On) return;
            try { TabletHost.Tick(); }
            catch (Exception e)
            {
                if (UnityEngine.Time.realtimeSinceStartup < _quietUntil) return;
                _quietUntil = UnityEngine.Time.realtimeSinceStartup + 60f;
                LoggerInstance.Error("The bot tablet failed a frame: " + e);
            }
        }

        public override void OnApplicationQuit()
        {
            if (_room)
            {
                try { InvBackups.Quit(); }
                catch (Exception) { }
            }
            if (!_registered) return;
            try { CommandService.CommandCollection.Unload(typeof(Entry).Assembly); }
            catch (Exception) { }
        }
    }
}
