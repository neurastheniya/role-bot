using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Discord;
using Discord.Commands;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;

namespace DiscordRoleBot.Services;

public class LoggingService
{
    private readonly ILogger<LoggingService> _logger;
    private readonly DiscordSocketClient _discord;
    private readonly CommandService _commands;

    public LoggingService(ILogger<LoggingService> logger, DiscordSocketClient discord, CommandService commands)
    {
        _logger = logger;
        _discord = discord;
        _commands = commands;
        
        _discord.Log += OnLogAsync;
        _commands.Log += OnLogAsync;
    }

    private Task OnLogAsync(LogMessage msg)
    {
        var logLevel = msg.Severity switch
        {
            LogSeverity.Critical => LogLevel.Critical,
            LogSeverity.Error => LogLevel.Error,
            LogSeverity.Warning => LogLevel.Warning,
            LogSeverity.Info => LogLevel.Information,
            LogSeverity.Verbose => LogLevel.Debug,
            LogSeverity.Debug => LogLevel.Trace,
            _ => LogLevel.Information
        };

        var message = msg.Exception?.ToString() ?? msg.Message;
        
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["Source"] = msg.Source
        }))
        {
            _logger.Log(logLevel, message);
        }

        return Task.CompletedTask;
    }
}