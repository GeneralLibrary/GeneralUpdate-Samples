// Samples share process-wide state: the Drivelution tracer hijacks Trace.Listeners and a single
// external logger, Core has a process-wide event bus and the embedded server uses a fixed flow.
// Serialize test classes so one class's run cannot detach another class's trace relay.
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
