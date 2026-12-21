using Android.Accounts;
using Android.App;
using Android.Content;
using Android.OS;

namespace CaptainsKompasSchedule;

/// <summary>
/// The account the schedule calendar belongs to. Calendar apps only list calendars of a real account, so the
/// app registers one of its own type, named after the site user; it has no credentials and nothing to
/// synchronise, and removing it in the system settings deletes the calendar.
/// </summary>
internal static class CalendarAccount
{
    public const string Type = "ru.mihaxxx.captains_kompas_schedule.account";

    public const string CalendarName = "Расписание";

    public const string FallbackName = CalendarName;

    public static void RemoveAll()
    {
        AccountManager manager = AccountManager.Get(Platform.AppContext)!;
        foreach (Account account in manager.GetAccountsByType(Type)!)
        {
            Remove(manager, account);
        }
    }

    private static void Remove(AccountManager manager, Account account)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(22))
        {
            manager.RemoveAccountExplicitly(account);
        }
        else
        {
            manager.RemoveAccount(account, null, null);
        }
    }

    public static Account Ensure(string name)
    {
        Account account = new(name, Type);
        AccountManager manager = AccountManager.Get(Platform.AppContext)!;
        foreach (Account stale in manager.GetAccountsByType(Type)!.Where(a => a.Name != name))
        {
            Remove(manager, stale);
        }

        if (!manager.GetAccountsByType(Type)!.Contains(account))
        {
            manager.AddAccountExplicitly(account, null, null);
        }

        return account;
    }
}

[Service(Exported = true)]
[IntentFilter(["android.accounts.AccountAuthenticator"])]
[MetaData("android.accounts.AccountAuthenticator", Resource = "@xml/authenticator")]
public class CalendarAuthenticatorService : Service
{
    private Authenticator? authenticator;

    public override IBinder? OnBind(Intent? intent) => (authenticator ??= new Authenticator(this)).IBinder;

    private sealed class Authenticator(Context context) : AbstractAccountAuthenticator(context)
    {
        public override Bundle? AddAccount(
            AccountAuthenticatorResponse? response, string? accountType, string? authTokenType, string[]? requiredFeatures, Bundle? options) => null;

        public override Bundle? ConfirmCredentials(AccountAuthenticatorResponse? response, Account? account, Bundle? options) => null;

        public override Bundle? EditProperties(AccountAuthenticatorResponse? response, string? accountType) => null;

        public override Bundle? GetAuthToken(
            AccountAuthenticatorResponse? response, Account? account, string? authTokenType, Bundle? options) => null;

        public override string? GetAuthTokenLabel(string? authTokenType) => null;

        public override Bundle? HasFeatures(AccountAuthenticatorResponse? response, Account? account, string[]? features) => null;

        public override Bundle? UpdateCredentials(
            AccountAuthenticatorResponse? response, Account? account, string? authTokenType, Bundle? options) => null;
    }
}

[Service(Exported = true)]
[IntentFilter(["android.content.SyncAdapter"])]
[MetaData("android.content.SyncAdapter", Resource = "@xml/syncadapter")]
public class CalendarSyncService : Service
{
    private SyncAdapter? adapter;

    public override IBinder? OnBind(Intent? intent) => (adapter ??= new SyncAdapter(this)).SyncAdapterBinder;

    private sealed class SyncAdapter(Context context) : AbstractThreadedSyncAdapter(context, true)
    {
        public override void OnPerformSync(
            Account? account, Bundle? extras, string? authority, ContentProviderClient? provider, SyncResult? syncResult)
        {
        }
    }
}
