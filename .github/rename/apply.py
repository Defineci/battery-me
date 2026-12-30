# one-time: renames the app from "Pil Göstergesi" to "Battery Me" (version 3.2)
import io, os, shutil, subprocess

def read(p):
    return io.open(p, encoding='utf-8', newline='').read()

def write(p, t):
    io.open(p, 'w', encoding='utf-8', newline='').write(t)

def edit(p, old, new):
    t = read(p)
    if t.count(old) != 1:
        raise SystemExit('%s: expected exactly once: %r' % (p, old))
    write(p, t.replace(old, new))

for p in subprocess.check_output(['git', 'ls-files'], text=True).split('\n'):
    if p and not p.startswith('.github/') and not p.endswith(('.png', '.ico')):
        t = read(p)
        for old, new in (('Pil Göstergesi', 'Battery Me'), ('Pil Gostergesi', 'Battery Me'), ('PilGostergesi', 'BatteryMe')):
            t = t.replace(old, new)
        write(p, t)

edit('src/App.cs', 'const string Version = "3.1"', 'const string Version = "3.2"')
edit('src/App.cs', 'AssemblyVersion("3.1.0.0")', 'AssemblyVersion("3.2.0.0")')
edit('src/App.cs', 'AssemblyFileVersion("3.1.0.0")', 'AssemblyFileVersion("3.2.0.0")')
edit('assets/app.manifest', 'version="3.0.0.0" name=', 'version="3.2.0.0" name=')
edit('src/Updater.cs', 'private const string ExeName', 'public const string ExeName')

edit('src/App.cs', r'instance = new Mutex(true, @"Local\BatteryMe_SingleInstance", out created);',
     '// still the old name, so that 3.1 and this version never run side by side\n'
     r'            instance = new Mutex(true, @"Local\PilGostergesi_SingleInstance", out created);')
edit('src/App.cs', 'try { Native.SetProcessDPIAware(); } catch { }',
     '''OldName.MoveData(AppPaths.Dir);   // before anything is written to the new folder
            string renamed = OldName.RenameExe(Application.ExecutablePath);
            if (renamed != null)
            {
                OldName.TakeOverStartup(renamed);
                ReleaseSingleInstance();
                try { System.Diagnostics.Process.Start(renamed); }
                catch (Exception ex) { Journal.Write("APP  ", "could not restart: " + ex.Message); }
                return;
            }
            try { Native.SetProcessDPIAware(); } catch { }''')
edit('src/App.cs', 'Startup.Repair(Application.ExecutablePath);',
     '''OldName.CleanUp(Application.ExecutablePath);
            OldName.TakeOverStartup(Application.ExecutablePath);
            Startup.Repair(Application.ExecutablePath);''')

edit('tests/Tests.cs', 'UpdaterTests(tmp);\n', 'UpdaterTests(tmp);\n            OldNameTests(tmp);\n')
edit('tests/Tests.cs', '    // ---------------------------------------------------------------- updates\n',
     '''    // ---------------------------------------------------------------- the old name
    private static void OldNameTests(string tmp)
    {
        string was = Path.Combine(tmp, "PilGostergesi"), now = Path.Combine(tmp, "BatteryMe");
        Directory.CreateDirectory(Path.Combine(was, "gecmis"));
        File.WriteAllText(Path.Combine(was, "ayar.txt"), "language=tr");
        OldName.MoveData(now);
        Ok(File.Exists(Path.Combine(now, "ayar.txt")) && Directory.Exists(Path.Combine(now, "gecmis")) && !Directory.Exists(was), "settings and history move to the new folder");

        string exe = Path.Combine(tmp, "PilGostergesi.exe"), fresh = Path.Combine(tmp, "BatteryMe.exe");
        File.WriteAllText(exe, "app");
        Eq(fresh, OldName.RenameExe(exe), "an updated 3.1 takes the new file name");
        Ok(File.Exists(fresh) && !File.Exists(exe), "the file is renamed, not copied");
        Ok(OldName.RenameExe(fresh) == null, "the new name is left alone");
        File.WriteAllText(exe, "old app");
        Ok(OldName.RenameExe(exe) == null && File.ReadAllText(fresh) == "app", "an existing BatteryMe.exe is not overwritten");
    }

    // ---------------------------------------------------------------- updates
''')

edit('README.md', 'If an older Battery Me is running', 'If the old Pil Göstergesi is running')
edit('README.tr.md', 'Eski Battery Me çalışıyorsa', 'Eski Pil Göstergesi çalışıyorsa')
edit('CHANGELOG.md', '\n## 3.1 (', '''
## 3.2 (2026-12)

- The app is now called Battery Me (it was Pil Göstergesi) and the file is BatteryMe.exe.
- Settings, history and "Start with Windows" carry over. Version 3.1 can update itself to it.

## 3.1 (''')

here = os.path.dirname(os.path.abspath(__file__))
shutil.copy(os.path.join(here, 'OldName.cs'), 'src/OldName.cs')
