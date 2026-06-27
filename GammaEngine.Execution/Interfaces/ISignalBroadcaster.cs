using GammaEngine.Core.Models;

namespace GammaEngine.Execution.Interfaces;

public interface ISignalBroadcaster
{
    void Publish(TradeSignal signal);
    event Action<TradeSignal>? OnSignal;
}
