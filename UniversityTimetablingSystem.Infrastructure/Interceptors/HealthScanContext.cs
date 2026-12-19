using System.Threading;

namespace UniversityTimetablingSystem.Infrastructure.Interceptors;

public static class HealthScanContext
{
    private static readonly AsyncLocal<bool> _isScanning = new AsyncLocal<bool>();

    public static bool IsScanning
    {
        get => _isScanning.Value;
        set => _isScanning.Value = value;
    }
}
