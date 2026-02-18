using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace DiscordRoleBot.Config;

public class BotConfig
{
    public string Token { get; set; } = string.Empty;
    public string CommandPrefix { get; set; } = "/";
    public ulong GuildId { get; set; }
    public ulong InviteChannelId { get; set; }
    public Dictionary<string, ulong> RoleMappings { get; set; } = new();
    public LogLevel MinimumLogLevel { get; set; } = LogLevel.Information;
}