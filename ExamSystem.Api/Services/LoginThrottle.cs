using System.Collections.Concurrent;

namespace ExamSystem.Api.Services;

/// <summary>
/// Jelszópróbálgatás elleni védelem: csak a SIKERTELEN belépéseket számolja, egy percre visszamenőleg.
/// - IP + e-mail párosonként legfeljebb <c>RateLimit:LoginPerMinute</c> (alap: 10) hibás próbálkozás,
/// - IP-címenként (sok különböző e-maillel) legfeljebb ennek ötszöröse.
/// Sikeres belépés törli az adott IP + e-mail számlálóját, így közös IP mögül (osztályterem)
/// akárhány diák beléphet egyszerre.
/// </summary>
public class LoginThrottle
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, Queue<DateTime>> _failures = new();
    private readonly int _perAccount;
    private readonly int _perIp;

    public LoginThrottle(IConfiguration config)
    {
        _perAccount = Math.Max(1, config.GetValue("RateLimit:LoginPerMinute", 10));
        _perIp = _perAccount * 5;
    }

    public bool IsBlocked(string ip, string email, DateTime now) =>
        Count(AccountKey(ip, email), now) >= _perAccount || Count(IpKey(ip), now) >= _perIp;

    public void RecordFailure(string ip, string email, DateTime now)
    {
        Add(AccountKey(ip, email), now);
        Add(IpKey(ip), now);
    }

    public void RecordSuccess(string ip, string email) => _failures.TryRemove(AccountKey(ip, email), out _);

    private static string AccountKey(string ip, string email) => $"a|{ip}|{email}";
    private static string IpKey(string ip) => $"i|{ip}";

    private int Count(string key, DateTime now)
    {
        if (!_failures.TryGetValue(key, out var queue))
            return 0;
        lock (queue)
        {
            Trim(queue, now);
            return queue.Count;
        }
    }

    private void Add(string key, DateTime now)
    {
        var queue = _failures.GetOrAdd(key, _ => new Queue<DateTime>());
        lock (queue)
        {
            Trim(queue, now);
            queue.Enqueue(now);
        }
    }

    private static void Trim(Queue<DateTime> queue, DateTime now)
    {
        while (queue.Count > 0 && now - queue.Peek() > Window)
            queue.Dequeue();
    }
}
