Manual QA checklist for BBSqueezeRsiStrategy + Approval Flow
=============================================================

1. Start the app locally (ensure environment variables for brokers are set).
2. Confirm the StrategyOrchestrator logs include both strategies: GammaVelocity and BBSqueezeRsi.
3. Trigger or wait for a MarketSnapshot that would satisfy the BBSqueezeRsi conditions (simulate by feeding snapshots in a test harness).
4. When a signal is produced, verify a console approval prompt appears (or native modal if integrated).
5. Approve with a quantity; confirm SmartRouter logs a routed order and RiskManager records order success.
6. Test timeout by not responding for 5 minutes; confirm approval times out and no order is placed.
7. Enable multiple strategies and confirm separate approvals appear per strategy for the same instrument.
