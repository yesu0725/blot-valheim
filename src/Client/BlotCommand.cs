using Jotunn.Entities;

namespace Blot
{
    // `blot ...` in the F5 console and `/blot ...` in chat. The server decides and
    // replies with Blot_Reply.
    internal class BlotCommand : ConsoleCommand
    {
        public override string Name => "blot";
        public override string Help => "Blot - offerings, blessings and rites. `blot help` lists the commands.";

        public override void Run(string[] args)
        {
            var error = BlotClient.SendCommand("blot " + string.Join(" ", args));
            if (error != null) BlotClient.Print(error);
        }
    }
}
