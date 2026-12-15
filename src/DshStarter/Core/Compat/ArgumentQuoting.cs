using System.Collections.Generic;
using System.Text;

namespace DshStarter.Core
{
    /// <summary>
    /// Quote arguments according to the Windows / MSVCRT convention used by node.exe and most native programs.
    /// cmd.exe has its own quoting rules and is handled by LaunchSpec.RawArguments instead.
    /// </summary>
    public static class ArgumentQuoting
    {
        public static string Quote(string argument)
        {
            if (argument == null) argument = string.Empty;
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0)
            {
                return argument;
            }

            StringBuilder builder = new StringBuilder();
            builder.Append('"');
            int backslashes = 0;
            for (int i = 0; i < argument.Length; i++)
            {
                char c = argument[i];
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }
                if (c == '"')
                {
                    builder.Append('\\', backslashes * 2 + 1);
                    builder.Append('"');
                    backslashes = 0;
                    continue;
                }
                if (backslashes > 0)
                {
                    builder.Append('\\', backslashes);
                    backslashes = 0;
                }
                builder.Append(c);
            }
            if (backslashes > 0) builder.Append('\\', backslashes * 2);
            builder.Append('"');
            return builder.ToString();
        }

        public static string Build(IEnumerable<string> arguments)
        {
            if (arguments == null) return string.Empty;
            StringBuilder builder = new StringBuilder();
            foreach (string argument in arguments)
            {
                if (builder.Length > 0) builder.Append(' ');
                builder.Append(Quote(argument));
            }
            return builder.ToString();
        }
    }
}
