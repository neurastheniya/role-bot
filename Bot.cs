using System;
using System.Linq;
using System.Threading.Tasks;
using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;
using DiscordRoleBot.Config;
using DiscordRoleBot.Services;

namespace DiscordRoleBot;

public class Bot
{
    private readonly ILogger<Bot> _logger;
    private readonly DiscordSocketClient _client;
    private readonly BotConfig _config;
    private readonly RoleService _roleService;

    public Bot(ILogger<Bot> logger, DiscordSocketClient client, BotConfig config, RoleService roleService)
    {
        _logger = logger;
        _client = client;
        _config = config;
        _roleService = roleService;
    }

    public async Task StartAsync()
    {
        _client.Ready += OnReadyAsync;
        _client.SlashCommandExecuted += HandleSlashCommandAsync;
        _client.UserJoined += OnUserJoinedAsync;

        await _client.LoginAsync(TokenType.Bot, _config.Token);
        await _client.StartAsync();

        await Task.Delay(-1);
    }

    private async Task OnReadyAsync()
    {
        _logger.LogInformation("Bot connected as {Username}", _client.CurrentUser.Username);
        
        // Регистрируем команды на сервере
        var guild = _client.GetGuild(_config.GuildId);
        if (guild != null)
        {
            // Удаляем старые команды
            await guild.DeleteApplicationCommandsAsync();
            
            // Создаем команду /role-list
            var listCommand = new SlashCommandBuilder()
                .WithName("role-list")
                .WithDescription("Показать список настроенных ролей");
                
            await guild.CreateApplicationCommandAsync(listCommand.Build());
            
            // Создаем команду /role-assign
            var assignCommand = new SlashCommandBuilder()
                .WithName("role-assign")
                .WithDescription("Выдать роли конкретному пользователю")
                .AddOption("user", ApplicationCommandOptionType.User, "Пользователь для выдачи ролей", isRequired: true);
                
            await guild.CreateApplicationCommandAsync(assignCommand.Build());
            
            // Создаем команду /role-refresh
            var refreshCommand = new SlashCommandBuilder()
                .WithName("role-refresh")
                .WithDescription("Обновить роли для всех участников");
                
            await guild.CreateApplicationCommandAsync(refreshCommand.Build());
            
            _logger.LogInformation("All slash commands registered for guild: {GuildName}", guild.Name);
        }
    }

    private async Task OnUserJoinedAsync(SocketGuildUser user)
    {
        try
        {
            // Проверяем, что это нужный сервер
            if (user.Guild.Id != _config.GuildId)
                return;

            _logger.LogInformation("User {Username} joined the server", user.Username);
            
            // Выдаем роли
            var result = await _roleService.AssignRolesAsync(user);
            
            // Если роли успешно выданы, отправляем приветствие
            if (result && _config.RoleMappings != null && _config.RoleMappings.Any())
            {
                // Отправляем приветствие в канал invite
                var channel = user.Guild.GetTextChannel(_config.InviteChannelId);
                if (channel != null)
                {
                    // Берем первую роль из списка
                    var firstRole = _config.RoleMappings.First().Value;
                    
                    var embed = new EmbedBuilder()
                        .WithTitle("Теперь ты в Шма!")
                        .WithDescription($"братишка/сестренка Шма, {user.Mention}!\n\nпомни одну мудрость, мы все Шма - Шма всё тебе и ты всё Шма")
                        .AddField("Выданные роли", $"<@&{firstRole}>")
                        .WithColor(Color.Green)
                        .Build();

                    await channel.SendMessageAsync(embed: embed);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing user join");
        }
    }

    private async Task HandleSlashCommandAsync(SocketSlashCommand command)
    {
        try
        {
            // Проверяем, что команда вызвана в правильном канале
            if (command.Channel.Id != _config.InviteChannelId)
            {
                await command.RespondAsync($"Команды можно использовать только в канале <#{_config.InviteChannelId}>", ephemeral: true);
                return;
            }

            // Сразу отвечаем, что начали обработку
            await command.DeferAsync();

            switch (command.Data.Name)
            {
                case "role-list":
                    await HandleListCommand(command);
                    break;
                case "role-assign":
                    await HandleAssignCommand(command);
                    break;
                case "role-refresh":
                    await HandleRefreshCommand(command);
                    break;
                default:
                    await command.ModifyOriginalResponseAsync(msg => 
                        msg.Content = "Неизвестная команда.");
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling slash command");
            try
            {
                await command.ModifyOriginalResponseAsync(msg => 
                    msg.Content = "Произошла ошибка при выполнении команды.");
            }
            catch
            {
                // Игнорируем ошибки при ответе
            }
        }
    }

    private async Task HandleListCommand(SocketSlashCommand command)
    {
        var roles = _config.RoleMappings;
        if (roles == null || roles.Count == 0)
        {
            await command.ModifyOriginalResponseAsync(msg => 
                msg.Content = "Роли не настроены в конфигурации.");
            return;
        }

        var roleList = string.Join("\n", roles.Select(r => $"{r.Key}: <@&{r.Value}>"));
        await command.ModifyOriginalResponseAsync(msg => 
            msg.Content = $"**Настроенные роли:**\n{roleList}");
    }

    private async Task HandleAssignCommand(SocketSlashCommand command)
    {
        var userOption = command.Data.Options.FirstOrDefault(o => o.Name == "user");
        if (userOption?.Value is not IGuildUser user)
        {
            await command.ModifyOriginalResponseAsync(msg => 
                msg.Content = "Не удалось обработать пользователя.");
            return;
        }

        var guild = _client.GetGuild(_config.GuildId);
        var socketUser = guild?.GetUser(user.Id);
        
        if (socketUser == null)
        {
            await command.ModifyOriginalResponseAsync(msg => 
                msg.Content = "Пользователь не найден на сервере.");
            return;
        }

        await command.ModifyOriginalResponseAsync(msg => 
            msg.Content = $"Выдаю роли пользователю {user.Mention}...");

        var result = await _roleService.AssignRolesAsync(socketUser);
        
        if (result)
        {
            await command.ModifyOriginalResponseAsync(msg => 
                msg.Content = $"Роли успешно выданы пользователю {user.Mention}");
        }
        else
        {
            await command.ModifyOriginalResponseAsync(msg => 
                msg.Content = "Не удалось выдать роли. Проверьте права бота.");
        }
    }

    private async Task HandleRefreshCommand(SocketSlashCommand command)
    {
        var guild = _client.GetGuild(_config.GuildId);
        if (guild == null)
        {
            await command.ModifyOriginalResponseAsync(msg => 
                msg.Content = "Не удалось получить информацию о сервере.");
            return;
        }

        await command.ModifyOriginalResponseAsync(msg => 
            msg.Content = "Начинаю обновление ролей...");

        var users = guild.Users.Where(u => !u.IsBot);
        var successCount = 0;
        var failCount = 0;
        var totalUsers = users.Count();
        var processedCount = 0;

        foreach (var user in users)
        {
            try
            {
                if (await _roleService.AssignRolesAsync(user))
                {
                    successCount++;
                }
                else
                {
                    failCount++;
                }
                
                processedCount++;
                
                if (processedCount % 5 == 0)
                {
                    await command.ModifyOriginalResponseAsync(msg => 
                        msg.Content = $"Обновление ролей... Прогресс: {processedCount}/{totalUsers}");
                }
                
                await Task.Delay(1000);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to refresh roles for {Username}", user.Username);
                failCount++;
            }
        }

        await command.ModifyOriginalResponseAsync(msg => 
            msg.Content = $"Обновление завершено. Успешно: {successCount}, Ошибок: {failCount}");
    }
}