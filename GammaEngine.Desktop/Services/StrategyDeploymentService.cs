using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using GammaEngine.Core.Interfaces;

namespace GammaEngine.Desktop.Services
{
    public class StrategyDeploymentService
    {
        private readonly ITradingController _controller;
        private readonly ILogger<StrategyDeploymentService> _logger;

        public StrategyDeploymentService(ITradingController controller, ILogger<StrategyDeploymentService> logger)
        {
            _controller = controller;
            _logger = logger;
        }

        public async Task DeployAsync(params IStrategy[] strategies)
        {
            foreach (var s in strategies)
            {
                s.IsEnabled = true;
                _logger.LogInformation("Enabled strategy {Strategy}", s.Name);
            }

            // start runner if not running
            await _controller.StartAsync();
        }

        public async Task StopAsync(params IStrategy[] strategies)
        {
            foreach (var s in strategies)
            {
                s.IsEnabled = false;
                _logger.LogInformation("Disabled strategy {Strategy}", s.Name);
            }

            await _controller.StopAsync();
        }
    }
}
