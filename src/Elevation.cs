using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;

namespace PickPin
{
    /// <summary>
    /// 管理者権限まわり。マニフェストで requireAdministrator にはしない
    /// (起動のたびに UAC が出て、自動開始もできなくなるため)。
    /// 通常は通常権限で動き、必要なときだけ runas で昇格再起動する。
    /// ログオン時の管理者自動開始は、最高権限で登録した
    /// タスクスケジューラのタスク経由なら UAC なしで起動できる。
    /// </summary>
    internal static class Elevation
    {
        public const string TaskName = "PickPinElevatedAutoStart";

        private static bool? _isElevated;

        public static bool IsElevated
        {
            get
            {
                if (_isElevated == null)
                {
                    try
                    {
                        using (var identity = WindowsIdentity.GetCurrent())
                        {
                            var principal = new WindowsPrincipal(identity);
                            _isElevated = principal.IsInRole(
                                WindowsBuiltInRole.Administrator);
                        }
                    }
                    catch { _isElevated = false; }
                }
                return _isElevated.Value;
            }
        }

        public static string ExePath
        {
            get { return Assembly.GetExecutingAssembly().Location; }
        }

        /// <summary>runas で自分を管理者権限で再起動する。
        /// UAC をキャンセルされたら false を返し、呼び出し側は
        /// そのまま通常権限で動き続ける。</summary>
        public static bool RestartElevated(string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = ExePath,
                    Arguments = arguments,
                    Verb = "runas",
                    UseShellExecute = true
                };
                Process.Start(psi);
                return true;
            }
            catch (Win32Exception)
            {
                // 1223: ユーザーが UAC をキャンセルした
                return false;
            }
            catch { return false; }
        }

        // ---- タスクスケジューラ(管理者自動開始) ----

        public static string BuildCreateTaskArguments(string exePath)
        {
            // /TR の中身は "\"C:\...\PickPin.exe\" --tray" という
            // 引用符付きコマンドライン。schtasks の引数として渡すため
            // 内側の引用符を \" でエスケープする。
            return "/Create /TN \"" + TaskName + "\"" +
                   " /TR \"\\\"" + exePath + "\\\" --tray\"" +
                   " /SC ONLOGON /RL HIGHEST /F";
        }

        public static string BuildDeleteTaskArguments()
        {
            return "/Delete /TN \"" + TaskName + "\" /F";
        }

        public static string BuildQueryTaskArguments()
        {
            return "/Query /TN \"" + TaskName + "\"";
        }

        private static int RunSchtasks(string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    p.WaitForExit(15000);
                    return p.HasExited ? p.ExitCode : -1;
                }
            }
            catch { return -1; }
        }

        public static bool TaskExists()
        {
            return RunSchtasks(BuildQueryTaskArguments()) == 0;
        }

        /// <summary>管理者自動開始タスクの登録/削除。
        /// 登録・削除には管理者権限が必要。exe の場所が変わっていたら
        /// /F で上書き登録して追従させる。</summary>
        public static bool ApplyElevatedAutoStartTask(bool enable)
        {
            if (enable)
                return RunSchtasks(BuildCreateTaskArguments(ExePath)) == 0;
            if (!TaskExists()) return true;
            return RunSchtasks(BuildDeleteTaskArguments()) == 0;
        }
    }
}
