using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Discord;
using Discord.Commands;
using Discord.WebSocket;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using DiscordRoleBot.Config;
using DiscordRoleBot.Services;

namespace DiscordRoleBot;

public static class Program
{
    public static IServiceProvider? ServiceProvider { get; private set; }

    public static async Task Main(string[] args)
    {
        var services = new ServiceCollection();
        await ConfigureServicesAsync(services);
        
        ServiceProvider = services.BuildServiceProvider();
        
        try
        {
            var bot = ServiceProvider.GetRequiredService<Bot>();
            await bot.StartAsync();
        }
        catch (Exception ex)
        {
            var loggerFactory = ServiceProvider.GetRequiredService<ILoggerFactory>();
            var logger = loggerFactory.CreateLogger("DiscordBot");
            logger.LogCritical(ex, "Bot failed to start");
        }
    }

    private static async Task ConfigureServicesAsync(IServiceCollection services)
    {
        // Создаем конфигурацию с поддержкой:
        // 1. appsettings.json (если есть)
        // 2. Переменных окружения (для Railway)
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables() // Теперь эта строка работает!
            .Build();

        // Создаем конфиг и заполняем его из разных источников
        var config = new BotConfig();
        
        // Заполняем из конфигурации (appsettings.json + переменные окружения)
        configuration.Bind(config);
        
        // Особенно важно для Railway - токен из переменной DISCORD_TOKEN
        var tokenFromEnv = Environment.GetEnvironmentVariable("DISCORD_TOKEN");
        if (!string.IsNullOrEmpty(tokenFromEnv))
        {
            config.Token = tokenFromEnv;
            Console.WriteLine("Токен загружен из переменной окружения DISCORD_TOKEN");
        }

        // Проверяем остальные переменные окружения
        if (ulong.TryParse(Environment.GetEnvironmentVariable("GuildId"), out var guildId))
        {
            config.GuildId = guildId;
            Console.WriteLine($"GuildId загружен из переменной окружения: {guildId}");
        }

        if (ulong.TryParse(Environment.GetEnvironmentVariable("InviteChannelId"), out var channelId))
        {
            config.InviteChannelId = channelId;
            Console.WriteLine($"InviteChannelId загружен из переменной окружения: {channelId}");
        }

        var prefixFromEnv = Environment.GetEnvironmentVariable("CommandPrefix");
        if (!string.IsNullOrEmpty(prefixFromEnv))
        {
            config.CommandPrefix = prefixFromEnv;
            Console.WriteLine($"CommandPrefix загружен из переменной окружения: {prefixFromEnv}");
        }

        // Роли можно передать через переменную окружения в формате JSON
        var rolesJson = Environment.GetEnvironmentVariable("RoleMappings");
        if (!string.IsNullOrEmpty(rolesJson))
        {
            try
            {
                var roles = JsonSerializer.Deserialize<Dictionary<string, ulong>>(rolesJson);
                if (roles != null)
                {
                    config.RoleMappings = roles;
                    Console.WriteLine("RoleMappings загружены из переменной окружения");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка при парсинге RoleMappings: {ex.Message}");
            }
        }

        services.AddSingleton(config);
        
        var discordConfig = new DiscordSocketConfig
        {
            GatewayIntents = GatewayIntents.AllUnprivileged | 
                            GatewayIntents.MessageContent |
                            GatewayIntents.GuildMembers |
                            GatewayIntents.Guilds,
            LogLevel = LogSeverity.Debug,
            AlwaysDownloadUsers = true
        };
        
        services.AddSingleton(new DiscordSocketClient(discordConfig));

        services.AddSingleton(new CommandService(new CommandServiceConfig
        {
            LogLevel = LogSeverity.Debug,
            DefaultRunMode = RunMode.Async,
            CaseSensitiveCommands = false
        }));

        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(config.MinimumLogLevel);
        });

        services.AddSingleton<LoggingService>();
        services.AddSingleton<RoleService>();
        services.AddSingleton<Bot>();

        var tempProvider = services.BuildServiceProvider();
        var commandService = tempProvider.GetRequiredService<CommandService>();
        await commandService.AddModulesAsync(typeof(Program).Assembly, tempProvider);
    }
}