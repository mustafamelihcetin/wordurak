using System.Runtime.ExceptionServices;

namespace Wordurak.Tests;

internal static class Sta
{
    /// <summary>WPF öğeleri yalnız STA iş parçacığında kurulabilir; xUnit testleri MTA'da koşar.</summary>
    public static void Run(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                test();
            }
            catch (Exception e)
            {
                failure = ExceptionDispatchInfo.Capture(e);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
