namespace PrintHistory.Contracts;

public enum LabelKind
{
    Label,
    Document,
}

public enum LabelStatus
{
    Printed,
    Failed,
}

/// <summary>Worked out from the labels when the job is stored.</summary>
public enum JobStatus
{
    Completed,
    PartiallyFailed,
    Failed,
}

public enum SortOrder
{
    Newest,
    Oldest,
}
