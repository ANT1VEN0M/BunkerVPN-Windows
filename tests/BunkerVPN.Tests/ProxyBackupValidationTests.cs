using BunkerVPN.Services;
using Microsoft.Win32;
using Xunit;

namespace BunkerVPN.Tests;

public sealed class ProxyBackupValidationTests
{
    private static SystemProxyManager.ProxyBackup ValidBackup() => new()
    {
        Entries = new()
        {
            new() { Name = "ProxyEnable", Exists = true, Kind = (int)RegistryValueKind.DWord, DwordValue = 1 },
            new() { Name = "ProxyServer", Exists = true, Kind = (int)RegistryValueKind.String, StringValue = "127.0.0.1:2080" },
            new() { Name = "ProxyOverride", Exists = false, Kind = (int)RegistryValueKind.String }
        }
    };

    [Fact]
    public void RestoreGuardAcceptsValueStillOwnedByBunkerVpn()
    {
        Assert.True(SystemProxyManager.ShouldRestoreValue(
            true, "127.0.0.1:2080", RegistryValueKind.String,
            true, "127.0.0.1:2080", RegistryValueKind.String));
    }

    [Fact]
    public void RestoreGuardPreservesValueChangedByUser()
    {
        Assert.False(SystemProxyManager.ShouldRestoreValue(
            true, "proxy.example:8080", RegistryValueKind.String,
            true, "127.0.0.1:2080", RegistryValueKind.String));
    }

    [Fact]
    public void RestoreGuardPreservesValueWhenRegistryTypeChanged()
    {
        Assert.False(SystemProxyManager.ShouldRestoreValue(
            true, 1, RegistryValueKind.DWord,
            true, "1", RegistryValueKind.String));
    }

    [Fact]
    public void RestoreGuardDetectsValueCreatedAfterVpnStarted()
    {
        Assert.False(SystemProxyManager.ShouldRestoreValue(
            true, "manual-proxy:3128", RegistryValueKind.String,
            false, null, RegistryValueKind.String));
    }

    [Fact]
    public void RestoreGuardAllowsRestoringPreviouslyAbsentValue()
    {
        Assert.True(SystemProxyManager.ShouldRestoreValue(
            false, null, RegistryValueKind.String,
            false, null, RegistryValueKind.String));
    }

    [Fact]
    public void AcceptsCompleteBackupIncludingPreviouslyAbsentValues()
    {
        Assert.True(SystemProxyManager.IsValidBackup(ValidBackup()));
    }

    [Fact]
    public void RejectsUnexpectedRegistryValueName()
    {
        var backup = ValidBackup();
        backup.Entries[2].Name = "Run";
        Assert.False(SystemProxyManager.IsValidBackup(backup));
    }

    [Fact]
    public void RejectsDuplicateValueNames()
    {
        var backup = ValidBackup();
        backup.Entries[2].Name = "ProxyServer";
        Assert.False(SystemProxyManager.IsValidBackup(backup));
    }

    [Fact]
    public void RejectsWrongRegistryValueKind()
    {
        var backup = ValidBackup();
        backup.Entries[0].Kind = (int)RegistryValueKind.String;
        Assert.False(SystemProxyManager.IsValidBackup(backup));
    }

    [Fact]
    public void RejectsMissingEntries()
    {
        var backup = ValidBackup();
        backup.Entries.RemoveAt(2);
        Assert.False(SystemProxyManager.IsValidBackup(backup));
    }

    [Fact]
    public void RejectsMismatchedStoredValueType()
    {
        var backup = ValidBackup();
        backup.Entries[1].DwordValue = 42;
        Assert.False(SystemProxyManager.IsValidBackup(backup));
    }

    [Fact]
    public void RejectsDataForAValueMarkedAsAbsent()
    {
        var backup = ValidBackup();
        backup.Entries[2].StringValue = "unexpected";
        Assert.False(SystemProxyManager.IsValidBackup(backup));
    }
}