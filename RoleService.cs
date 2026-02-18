using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;
using DiscordRoleBot.Config;

namespace DiscordRoleBot.Services;

public class RoleService
{
    private readonly ILogger<RoleService> _logger;
    private readonly BotConfig _config;
    private readonly Dictionary<ulong, DateTime> _cooldowns;
    private readonly SemaphoreSlim _semaphore;

    public RoleService(ILogger<RoleService> logger, BotConfig config)
    {
        _logger = logger;
        _config = config;
        _cooldowns = new Dictionary<ulong, DateTime>();
        _semaphore = new SemaphoreSlim(1, 1);
    }

    public async Task<bool> AssignRolesAsync(SocketGuildUser user)
    {
        try
        {
            if (user.Guild.Id != _config.GuildId)
            {
                _logger.LogWarning("Attempted to assign roles in wrong guild");
                return false;
            }

            if (IsOnCooldown(user.Id))
            {
                _logger.LogWarning("User {UserId} is on cooldown", user.Id);
                return false;
            }

            var rolesToAdd = new List<IRole>();
            
            foreach (var mapping in _config.RoleMappings)
            {
                var role = user.Guild.GetRole(mapping.Value);
                if (role != null && !user.Roles.Contains(role))
                {
                    rolesToAdd.Add(role);
                    _logger.LogDebug("Will assign role {RoleName} to {Username}", role.Name, user.Username);
                }
            }

            if (rolesToAdd.Count == 0)
            {
                _logger.LogInformation("No roles to assign to {Username}", user.Username);
                return false;
            }

            await user.AddRolesAsync(rolesToAdd);
            _logger.LogInformation("Assigned {Count} roles to {Username}", rolesToAdd.Count, user.Username);
            
            SetCooldown(user.Id);
            
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to assign roles to {Username}", user.Username);
            return false;
        }
    }

    private bool IsOnCooldown(ulong userId)
    {
        _semaphore.Wait();
        try
        {
            return _cooldowns.TryGetValue(userId, out var cooldown) && 
                   DateTime.UtcNow < cooldown;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private void SetCooldown(ulong userId, int seconds = 30)
    {
        _semaphore.Wait();
        try
        {
            _cooldowns[userId] = DateTime.UtcNow.AddSeconds(seconds);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task ClearCooldown(ulong userId)
    {
        await _semaphore.WaitAsync();
        try
        {
            _cooldowns.Remove(userId);
        }
        finally
        {
            _semaphore.Release();
        }
    }
}