namespace VRAssessment.Feedback
{
    /// <summary>Every moment that produces audio and/or haptic feedback.</summary>
    public enum FeedbackEvent
    {
        Hover = 0,
        Grab = 1,
        Place = 2,
        Wrong = 3,
        Complete = 4,
        Press = 5,      // UI poke button pressed
    }
}
