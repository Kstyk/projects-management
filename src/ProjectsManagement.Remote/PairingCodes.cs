using System.Security.Cryptography;
using System.Text;

namespace ProjectsManagement.Remote;

/// <summary>
/// The one-time code shown on this computer while another device is being paired.
/// It expires after <see cref="Lifetime"/> and is thrown away after a few wrong guesses,
/// so it cannot be brute-forced.
/// </summary>
public sealed class PairingCodes(TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);
    public const int MaxFailedAttempts = 5;

    private readonly Lock _lock = new();
    private string? _code;
    private DateTimeOffset _expiresAt;
    private int _failedAttempts;

    public PairingCodes() : this(TimeProvider.System)
    {
    }

    /// <summary>When the current code stops working, or <c>null</c> when no code is active.</summary>
    public DateTimeOffset? ExpiresAt
    {
        get
        {
            lock (_lock)
            {
                return IsActive() ? _expiresAt : null;
            }
        }
    }

    /// <summary>Creates a new 6-digit code, replacing any previous one.</summary>
    public string CreateCode()
    {
        lock (_lock)
        {
            _code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            _expiresAt = time.GetUtcNow() + Lifetime;
            _failedAttempts = 0;
            return _code;
        }
    }

    /// <summary>Checks a code sent by a device. A correct code can only be used once.</summary>
    public bool TryUse(string? code)
    {
        lock (_lock)
        {
            if (!IsActive() || code is null)
            {
                return false;
            }

            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(code.Trim()), Encoding.ASCII.GetBytes(_code!)))
            {
                _code = null;
                return true;
            }

            if (++_failedAttempts >= MaxFailedAttempts)
            {
                _code = null;
            }

            return false;
        }
    }

    public void Cancel()
    {
        lock (_lock)
        {
            _code = null;
        }
    }

    private bool IsActive() => _code is not null && time.GetUtcNow() < _expiresAt;
}
