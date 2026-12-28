using System;

namespace ZapretTray.Core
{
    /// <summary>Аргументы запуска трея: --chain, --resume-chain и внутренний --self-update-ready.</summary>
    public sealed class StartupArguments
    {
        public const string ChainArg = "--chain";
        public const string ResumeChainArg = "--resume-chain";
        public const string SelfUpdateReadyArg = "--self-update-ready";

        public bool Chain { get; set; }
        public bool ResumeChain { get; set; }
        public string ReadyEventName { get; set; }

        public StartupArguments()
        {
            ReadyEventName = "";
        }

        public static StartupArguments Parse(string[] args)
        {
            StartupArguments result = new StartupArguments();
            if (args == null) return result;
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i] ?? "";
                if (string.Equals(arg, ChainArg, StringComparison.OrdinalIgnoreCase))
                {
                    result.Chain = true;
                }
                else if (string.Equals(arg, ResumeChainArg, StringComparison.OrdinalIgnoreCase))
                {
                    result.ResumeChain = true;
                }
                else if (string.Equals(arg, SelfUpdateReadyArg, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length && !string.IsNullOrEmpty(args[i + 1]))
                    {
                        result.ReadyEventName = args[i + 1];
                        i++;
                    }
                }
            }
            return result;
        }
    }
}
