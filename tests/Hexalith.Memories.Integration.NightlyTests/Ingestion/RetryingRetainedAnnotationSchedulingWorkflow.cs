namespace Hexalith.Memories.IntegrationTests.Ingestion;

using Dapr.Workflow;

using Hexalith.Memories.Server.Activities.Cases;

/// <summary>Exercises real retry delivery to the retained annotation scheduling activity.</summary>
internal sealed class RetryingRetainedAnnotationSchedulingWorkflow : Workflow<AnnotationProjectionInput, string>
{
    /// <inheritdoc />
    public override Task<string> RunAsync(WorkflowContext context, AnnotationProjectionInput input)
        => context.CallActivityAsync<string>(nameof(ScheduleAnnotationIngestionActivity), input,
            new WorkflowTaskOptions(new WorkflowRetryPolicy(maxNumberOfAttempts: 2, firstRetryInterval: TimeSpan.FromSeconds(1))));
}
