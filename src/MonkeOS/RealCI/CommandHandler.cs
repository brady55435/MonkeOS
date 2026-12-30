using System;
using System.Collections.Generic;
using System.Linq;
using GorillaComputer.Behaviours;
using UnityEngine;

namespace GorillaComputer.RealCI
{
    public class Command
    {
        public string Name { get; }
        public string ArgumentTypes { get; }
        public Func<string[], string> Callback { get; }

        public Command(string name, string argumentTypes, Func<string[], string> callback)
        {
            Name = name;
            ArgumentTypes = argumentTypes;
            Callback = callback;
        }
    }

    public class CommandHandler
    {
        private readonly Dictionary<string, Command> _commands = new(StringComparer.OrdinalIgnoreCase);

        public CommandHandler()
        {
            RegisterDefaults();
        }

        private void RegisterDefaults()
        {
            AddCommand(new Command("help", "", _ =>
            {
                return "Commands:\n" + string.Join("\n", _commands.Values.Select(c =>
                    string.IsNullOrEmpty(c.ArgumentTypes) ? $"  {c.Name}" : $"  {c.Name} {c.ArgumentTypes}"));
            }));

            AddCommand(new Command("setname", "<name>", args =>
            {
                if (args.Length < 1) return "Usage: setname <name>";
                return BaseGameInterface.SetName(args[0])
                    ? $"Name set to {args[0]}"
                    : "Invalid or blocked name.";
            }));

            AddCommand(new Command("setcolor", "<r> <g> <b>", args =>
            {
                if (args.Length < 3 ||
                    !float.TryParse(args[0], out float r) ||
                    !float.TryParse(args[1], out float g) ||
                    !float.TryParse(args[2], out float b))
                    return "Usage: setcolor <0-9> <0-9> <0-9>";

                if (r > 1f || g > 1f || b > 1f)
                {
                    r /= 9f; g /= 9f; b /= 9f;
                }
                BaseGameInterface.SetColor(r, g, b);
                return "Color updated!";
            }));

            AddCommand(new Command("join", "<code>", args =>
            {
                if (args.Length < 1) return "Usage: join <code>";
                BaseGameInterface.JoinRoom(args[0]);
                return $"Joining room {args[0].ToUpperInvariant()}...";
            }));

            AddCommand(new Command("leave", "", _ =>
            {
                BaseGameInterface.Disconnect();
                return "Leaving room...";
            }));

            AddCommand(new Command("theme", "<monke|legacy|ci>", args =>
            {
                if (args.Length < 1) return "Usage: theme <monke|legacy|ci>";
                var main = Singleton<Main>.Instance;
                if (main == null) return "Main not ready.";
                string t = args[0].ToLowerInvariant();
                if (t.StartsWith("m")) { main.SetTheme(Main.MonitorTheme.MonkeOS); return "Switched to MonkeOS."; }
                if (t.StartsWith("l") || t == "classic") { main.SetTheme(Main.MonitorTheme.ClassicCI); return "Switched to Legacy CI."; }
                if (t.StartsWith("c") || t.StartsWith("r")) { main.SetTheme(Main.MonitorTheme.RealCI); return "Switched to CI."; }
                return "Unknown theme. Use: monke, legacy, ci";
            }));
        }

        public void AddCommand(Command cmd)
        {
            if (cmd == null || string.IsNullOrWhiteSpace(cmd.Name)) return;
            _commands[cmd.Name] = cmd;
        }

        public IReadOnlyCollection<Command> GetAllCommands() => _commands.Values;

        public bool Execute(string input, out string result)
        {
            result = "";
            if (string.IsNullOrWhiteSpace(input)) return false;

            string[] parts = input.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;

            if (_commands.TryGetValue(parts[0], out var cmd))
            {
                string[] args = parts.Skip(1).ToArray();
                try
                {
                    result = cmd.Callback(args) ?? "";
                }
                catch (Exception ex)
                {
                    result = $"Error: {ex.Message}";
                }
                return true;
            }

            result = $"Command '{parts[0]}' not found. Type 'help'.";
            return false;
        }
    }
}
