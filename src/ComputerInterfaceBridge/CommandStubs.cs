using System;

namespace ComputerInterface
{
    public class Command
    {
        public string Name;
        public Type[] ArgumentTypes;
        public Func<object[], string> Callback;

        public Command(string name, Type[] argumentTypes, Func<object[], string> callback)
        {
            Name = name;
            ArgumentTypes = argumentTypes;
            Callback = callback;
        }
    }

    public class CommandToken
    {
        public Command Command { get; }
        private readonly Action<CommandToken> _unregister;

        public CommandToken(Command command, Action<CommandToken> unregister = null)
        {
            Command = command;
            _unregister = unregister;
        }

        public void UnregisterCommand()
        {
            _unregister?.Invoke(this);
        }
    }

    public class CommandHandler
    {
        public CommandToken AddCommand(Command command)
        {
            return new CommandToken(command);
        }
    }

    public class CustomScreenInfo
    {
        public string Color;
        public UnityEngine.Color TextColor;
    }
}
