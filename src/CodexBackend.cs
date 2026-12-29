using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class AssignmentRequest
{
    public bool ComputerUse;
    public bool Humanize;
    public string DraftBatchPath;
    public bool Autosubmit;
    public string Material;
    public string Instructions;
    public string[] Files;
}

internal sealed class CodexResult
{
    public string Answer;
    public string SessionId;
}

internal static class CodexBackend
{
    private const string DesktopChat = "codex://threads/new";
    private const string CodexPackageFamily = "OpenAI.Codex_2p2nqsd0c76g0";
    public static bool HasDesktopApp()
    {
        return FindStorePackagePaths().Any();
    }

    public static bool? CheckCliSignIn(string executable)
    {
        if (string.IsNullOrEmpty(executable))
            return null;
        var startInfo = new ProcessStartInfo(executable, "login status")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using (var process = Process.Start(startInfo))
        {
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(2500))
            {
                StopProcess(process);
                return null;
            }
            if (process.ExitCode == 0)
                return true;
            if (!Task.WaitAll(new Task[] { output, error }, 500))
                return null;
            return (output.Result + error.Result).IndexOf("not logged in", StringComparison.OrdinalIgnoreCase) >= 0
                ? (bool?)false : null;
        }
    }

    public static string FindCli()
    {
        var configured = Environment.GetEnvironmentVariable("CODEX_CLI_PATH");
        if (File.Exists(configured) && String.Equals(Path.GetExtension(configured), ".exe", StringComparison.OrdinalIgnoreCase))
            return Path.GetFullPath(configured);

        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        var candidates = path.Split(Path.PathSeparator).Select(value => value.Trim().Trim('"'))
            .Where(value => value.Length > 0 && value.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathRooted(value))
            .ToArray();

        foreach (var directory in candidates)
        {
            var executable = Path.Combine(directory, "codex.exe");
            if (File.Exists(executable))
                return executable;
        }

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var launcher = candidates.Select(directory => Path.Combine(directory, "codex.cmd"))
            .Concat(new[] { Path.Combine(appData, "npm", "codex.cmd") });
        foreach (var shim in launcher.Where(File.Exists))
        {
            var modules = Path.Combine(Path.GetDirectoryName(shim), "node_modules", "@openai", "codex");
            string architecture = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ??
                Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "AMD64";
            string platform = architecture.Equals("ARM64", StringComparison.OrdinalIgnoreCase) ? "arm64" : "x64";
            string triple = platform == "arm64" ? "aarch64-pc-windows-msvc" : "x86_64-pc-windows-msvc";
            var nested = Path.Combine("node_modules", "@openai", "codex-win32-" + platform);
            foreach (var folder in new[] { modules, Path.Combine(modules, nested), modules + "-win32-" + platform })
            {
                foreach (var binaryDirectory in new[] { "bin", "codex" })
                {
                    var executable = Path.Combine(folder, "vendor", triple, binaryDirectory, "codex.exe");
                    if (File.Exists(executable))
                        return executable;
                }
            }
        }

        var bundledResources = Environment.GetEnvironmentVariable("CODEX_ELECTRON_RESOURCES_PATH");
        var desktopResources = FindStorePackagePaths().Select(pathName => Path.Combine(pathName, "app", "resources"));
        foreach (var directory in new[] { bundledResources }.Concat(desktopResources))
        {
            if (String.IsNullOrWhiteSpace(directory))
                continue;
            var executable = Path.Combine(directory, "codex.exe");
            if (File.Exists(executable))
                return executable;
            executable = Path.Combine(directory, "bin", "codex.exe");
            if (File.Exists(executable))
                return executable;
        }
        return null;
    }

    private static string LoadWorkflow()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Workflow.txt");
        try
        {
            return File.ReadAllText(path, Encoding.UTF8);
        }
        catch (FileNotFoundException)
        {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Workflow.txt"))
            {
                if (resource == null)
                    throw new InvalidOperationException("The assignment workflow is missing from this build.");
                using (var reader = new StreamReader(resource, Encoding.UTF8))
                    return reader.ReadToEnd();
            }
        }
        catch (IOException ex)
        {
            throw new InvalidOperationException("Couldn't read " + path + ". Check that the file is accessible, then try again.", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InvalidOperationException("Couldn't read " + path + ". Check its permissions, then try again.", ex);
        }
    }

    public static string BuildPrompt(AssignmentRequest request)
    {
        if (request == null)
            throw new ArgumentNullException("request");

        string workflow = LoadWorkflow();
        var prompt = new StringBuilder();
        if (request.Humanize)
        {
            prompt.AppendLine("@Chrome Use my already-open regular Chrome window for every ZeroGPT check.");
            prompt.AppendLine();
        }
        prompt.AppendLine("Master Prompt setup completed in Assignment Desk.");
        prompt.AppendLine("Intake is complete. Apply these settings and start at step 1 of the workflow.");
        prompt.AppendLine("Computer Use: " + (request.ComputerUse ? "Yes" : "No"));
        prompt.AppendLine("Manual humanizing: " + (request.Humanize ? "Yes" : "No"));
        if (!request.Humanize)
            prompt.AppendLine("Skip ZeroGPT entirely, even if the workflow or assignment instructions below mention it.");
        if (request.Humanize && !String.IsNullOrEmpty(request.DraftBatchPath))
            prompt.AppendLine("Assignment Desk draft batch file: " + request.DraftBatchPath);
        prompt.AppendLine("Autosubmit: " + (request.ComputerUse && request.Autosubmit ? "Yes" : "No"));
        prompt.AppendLine();
        prompt.AppendLine("Assignment source supplied by the user:");
        prompt.AppendLine(String.IsNullOrWhiteSpace(request.Material) ? "See the selected files below." : request.Material.Trim());
        var files = request.Files ?? new string[0];
        if (files.Length != 0)
        {
            prompt.AppendLine();
            prompt.AppendLine("Selected local file paths:");
            foreach (var file in files)
                prompt.AppendLine("- " + file);
            prompt.AppendLine("Use the selected files as assignment material. If a required file cannot be read, ask me to attach it here.");
        }
        prompt.AppendLine();
        prompt.AppendLine("Special instructions from the user:");
        prompt.AppendLine(String.IsNullOrWhiteSpace(request.Instructions) ? "None." : request.Instructions.Trim());
        prompt.AppendLine();
        prompt.AppendLine("Workflow to follow after the intake:");
        prompt.Append(workflow.Trim());
        return prompt.ToString();
    }

    public static bool OpenDesktop(string prompt)
    {
        // Deep links prefill a draft. Keep a paste-ready copy for apps opened from a cold start.
        Clipboard.SetText(prompt);
        var url = DesktopChat + "?prompt=" + Uri.EscapeDataString(prompt.Length <= 10000 ? prompt : "");
        if (prompt.Length <= 10000 && url.Length <= 12000)
        {
            try
            {
                LaunchDesktop(url);
                return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // The desktop app can still open a blank composer for a paste.
            }
        }
        LaunchDesktop(DesktopChat);
        return false;
    }

    public static Task<CodexResult> RunAsync(string cli, AssignmentRequest request, string sessionId,
        string followUp, Action<string> onStatus, CancellationToken cancel)
    {
        return Task.Run(() => Run(cli, request, sessionId, followUp, onStatus, cancel), cancel);
    }

    private static CodexResult Run(string cli, AssignmentRequest request, string sessionId,
        string followUp, Action<string> onStatus, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if (!File.Exists(cli))
            throw new InvalidOperationException("Codex CLI could not be found. Install it or open this assignment in Codex desktop.");
        if (request.ComputerUse || request.Humanize)
            throw new InvalidOperationException("Open this assignment in Codex desktop to use its browser controls.");

        bool resume = !String.IsNullOrWhiteSpace(followUp);
        Guid session;
        if (resume && !Guid.TryParse(sessionId, out session))
            throw new InvalidOperationException("This result has no Codex session to continue. Start a new assignment in the app or in Codex desktop.");

        var workspace = Path.Combine(Path.GetTempPath(), "AssignmentDesk-Codex");
        Directory.CreateDirectory(workspace);
        var outputFile = Path.Combine(workspace, Guid.NewGuid().ToString("N") + ".txt");
        var arguments = new List<string> { "-a", "never", "-s", "read-only", "exec" };
        if (resume)
            arguments.Add("resume");
        arguments.AddRange(new[] { "--json", "--skip-git-repo-check", "-o", outputFile });

        if (!resume)
        {
            foreach (var file in request.Files ?? new string[0])
            {
                if (!File.Exists(file))
                    throw new FileNotFoundException("The selected assignment file is no longer available.", file);
                if (IsImage(file))
                    arguments.Add("--image=" + file);
            }
        }
        else
        {
            arguments.Add(sessionId);
        }
        arguments.Add("-");

        var startInfo = new ProcessStartInfo(cli, String.Join(" ", arguments.Select(QuoteArgument)))
        {
            WorkingDirectory = workspace,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        var events = new CodexEvents(sessionId, onStatus);
        try
        {
            using (var process = Process.Start(startInfo))
            using (cancel.Register(() => StopProcess(process)))
            {
                var stderr = process.StandardError.ReadToEndAsync();
                var readEvents = Task.Run(() => ReadEvents(process.StandardOutput, events));
                SendPrompt(process, resume ? followUp.Trim() : BuildPrompt(request), cancel);
                process.WaitForExit();
                cancel.ThrowIfCancellationRequested();
                readEvents.GetAwaiter().GetResult();
                var diagnostics = stderr.GetAwaiter().GetResult();
                if (process.ExitCode != 0 || events.TurnFailed)
                    throw new InvalidOperationException(events.FailureMessage(diagnostics));

                var answer = File.Exists(outputFile) ? File.ReadAllText(outputFile, Encoding.UTF8).Trim() : "";
                if (String.IsNullOrWhiteSpace(answer))
                    answer = events.Answer;
                if (String.IsNullOrWhiteSpace(answer))
                    throw new InvalidOperationException(events.FailureMessage(diagnostics));
                return new CodexResult { Answer = answer, SessionId = events.SessionId };
            }
        }
        finally
        {
            try { File.Delete(outputFile); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void LaunchDesktop(string url)
    {
        using (var launcher = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })) { }
    }

    private static void SendPrompt(Process process, string prompt, CancellationToken cancel)
    {
        try
        {
            using (var input = process.StandardInput.BaseStream)
            {
                var bytes = Encoding.UTF8.GetBytes(prompt);
                input.Write(bytes, 0, bytes.Length);
            }
        }
        catch (IOException)
        {
            // A CLI that rejects its arguments or lacks credentials can close stdin before reading.
            cancel.ThrowIfCancellationRequested();
        }
    }

    private static void StopProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill();
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private static void ReadEvents(StreamReader reader, CodexEvents events)
    {
        string line;
        while ((line = reader.ReadLine()) != null)
            events.Add(line);
    }

    private static bool IsImage(string path)
    {
        var extension = Path.GetExtension(path);
        return new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp" }.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    // Windows parses backslashes immediately before quotes and the closing quote specially.
    private static string QuoteArgument(string value)
    {
        var result = new StringBuilder("\"");
        int slashes = 0;
        foreach (char character in value)
        {
            if (character == '\\')
            {
                slashes++;
                continue;
            }
            result.Append('\\', character == '"' ? slashes * 2 + 1 : slashes);
            result.Append(character);
            slashes = 0;
        }
        result.Append('\\', slashes * 2);
        return result.Append('"').ToString();
    }

    private static IEnumerable<string> FindStorePackagePaths()
    {
        uint count = 0;
        uint chars = 0;
        const int bufferTooSmall = 122;
        if (GetPackagesByPackageFamily(CodexPackageFamily, ref count, null, ref chars, IntPtr.Zero) != bufferTooSmall)
            yield break;

        var names = new IntPtr[count];
        var buffer = new char[chars];
        // The API returns pointers into its character buffer. Keep it pinned while reading them.
        var pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            if (GetPackagesByPackageFamily(CodexPackageFamily, ref count, names, ref chars, pin.AddrOfPinnedObject()) != 0)
                yield break;
            for (int index = 0; index < count; index++)
            {
                var fullName = Marshal.PtrToStringUni(names[index]);
                uint pathChars = 0;
                if (GetPackagePathByFullName(fullName, ref pathChars, null) != bufferTooSmall)
                    continue;
                var location = new StringBuilder((int)pathChars);
                if (GetPackagePathByFullName(fullName, ref pathChars, location) == 0)
                    yield return location.ToString();
            }
        }
        finally
        {
            pin.Free();
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackagesByPackageFamily(string family, ref uint count, [Out] IntPtr[] names,
        ref uint chars, IntPtr buffer);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackagePathByFullName(string fullName, ref uint chars, [Out] StringBuilder path);

    private sealed class CodexEvents
    {
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
        private readonly Action<string> update;
        private string error;
        private string status;
        public string SessionId;
        public string Answer;
        public bool TurnFailed;

        public CodexEvents(string sessionId, Action<string> update)
        {
            SessionId = sessionId;
            this.update = update;
        }

        public void Add(string line)
        {
            if (!line.StartsWith("{", StringComparison.Ordinal))
                return;
            Dictionary<string, object> item;
            try { item = json.Deserialize<Dictionary<string, object>>(line); }
            catch (ArgumentException) { return; }
            catch (InvalidOperationException) { return; }
            if (item == null)
                return;

            switch (Text(item, "type"))
            {
                case "thread.started":
                    SessionId = Text(item, "thread_id") ?? SessionId;
                    SetStatus("Connected to Codex…");
                    break;
                case "turn.started":
                    SetStatus("Codex is working…");
                    break;
                case "item.started":
                    var started = Object(item, "item");
                    if (Text(started, "type") == "command_execution" || Text(started, "type") == "web_search")
                        SetStatus("Codex is reviewing the assignment…");
                    break;
                case "item.completed":
                    var completed = Object(item, "item");
                    if (Text(completed, "type") == "agent_message")
                        Answer = Text(completed, "text");
                    break;
                case "error":
                    error = Text(item, "message") ?? error;
                    break;
                case "turn.failed":
                    TurnFailed = true;
                    error = Text(Object(item, "error"), "message") ?? error;
                    break;
            }
        }

        public string FailureMessage(string stderr)
        {
            var detail = error;
            if (String.IsNullOrWhiteSpace(detail))
            {
                detail = stderr.Split('\n').Select(line => line.Trim())
                    .LastOrDefault(line => line.Length > 0 && !line.StartsWith("WARNING", StringComparison.OrdinalIgnoreCase));
            }
            if (String.IsNullOrWhiteSpace(detail))
                return "Codex ended without a result. Check that Codex CLI is signed in, then try again.";
            return "Codex couldn't finish the assignment.\r\n\r\n" + detail;
        }

        private void SetStatus(string next)
        {
            if (status == next)
                return;
            status = next;
            if (update != null)
                update(next);
        }

        private static Dictionary<string, object> Object(Dictionary<string, object> source, string key)
        {
            object value;
            return source != null && source.TryGetValue(key, out value) ? value as Dictionary<string, object> : null;
        }

        private static string Text(Dictionary<string, object> source, string key)
        {
            object value;
            return source != null && source.TryGetValue(key, out value) ? value as string : null;
        }
    }
}
