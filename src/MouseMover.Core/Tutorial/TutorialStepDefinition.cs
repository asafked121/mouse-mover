namespace MouseMover.Core.Tutorial;

/// <summary>A single step in the interactive spotlight tutorial.</summary>
public sealed record TutorialStepDefinition(
    int StepNumber,
    int TotalSteps,
    string TargetId,
    string Title,
    string Description,
    bool IsInteractive);
