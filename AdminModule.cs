using System;
using System.Linq;
using System.Threading.Tasks;
using Discord;
using Discord.Commands;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;
using DiscordRoleBot.Services;
using DiscordRoleBot.Config;

namespace DiscordRoleBot.Modules;

[Group("roles")]
[RequireUserPermission(GuildPermission.Administrator)]
public class AdminModule : ModuleBase<SocketCommandContext>
{
    private readonly ILogger<AdminModule> _logger;
    private readonly RoleService _roleService;
    private readonly BotConfig _config;

    public AdminModule(ILogger<AdminModule> logger, RoleService roleService, BotConfig config)
    {
        _logger = logger;
        _roleService = roleService;
        _config = config;
    }

    [Command("assign")]
    [Summary("Выдать роли конкретному пользователю")]
    public async Task AssignRolesToUserAsync(IGuildUser user)
    {
        if (user is not SocketGuildUser socketUser)
        {
            await ReplyAsync("Не удалось обработать пользователя.");
            return;
        }

        var result = await _roleService.AssignRolesAsync(socketUser);
        
        if (result)
        {
            await ReplyAsync($"Роли успешно выданы пользователю {user.Mention}");
        }
        else
        {
            await ReplyAsync("Не удалось выдать роли. Проверьте права бота.");
        }
    }

    [Command("list")]
    [Summary("Показать список настроенных ролей")]
    public async Task ListConfiguredRolesAsync()
    {
        if (_config.RoleMappings == null || _config.RoleMappings.Count == 0)
        {
            await ReplyAsync("Роли не настроены в конфигурации.");
            return;
        }

        var embed = new EmbedBuilder()
            .WithTitle("Настроенные роли")
            .WithColor(Color.Blue);

        foreach (var mapping in _config.RoleMappings)
        {
            var role = Context.Guild.GetRole(mapping.Value);
            embed.AddField(mapping.Key, role?.Mention ?? "Роль не найдена", true);
        }

        await ReplyAsync(embed: embed.Build());
    }

    [Command("refresh")]
    [Summary("Обновить роли для всех участников")]
    public async Task RefreshAllRolesAsync()
    {
        var reply = await ReplyAsync("Начинаю обновление ролей...");
        
        var users = Context.Guild.Users.Where(u => !u.IsBot);
        var successCount = 0;
        var failCount = 0;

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
                
                await Task.Delay(1000);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to refresh roles for {Username}", user.Username);
                failCount++;
            }
        }

        await reply.ModifyAsync(msg => 
            msg.Content = $"Обновление завершено. Успешно: {successCount}, Ошибок: {failCount}");
    }
}