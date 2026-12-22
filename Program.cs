using System.Text.Json;

try
{
    if (args.Length != 1)
        throw new ArgumentException("Pass one path to a JSON input file, such as sample.json.");
    string path = Path.GetFullPath(args[0]);
    using var data = JsonDocument.Parse(File.ReadAllText(path));
    CheckFields(data.RootElement);
    Console.WriteLine(JsonSerializer.Serialize(
        Analyze(data.RootElement, Path.GetDirectoryName(path)!),
        new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    return 0;
}
catch (Exception error) when (error is IOException or JsonException or FormatException
                               or ArgumentException or InvalidOperationException
                               or KeyNotFoundException or ArithmeticException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static string RequiredText(JsonElement item, string property)
{
    string? value = item.GetProperty(property).GetString();
    if (string.IsNullOrWhiteSpace(value))
        throw new ArgumentException($"{property} needs a value.");
    return value;
}

static void CheckFields(JsonElement node)
{
    if (node.ValueKind == JsonValueKind.Array)
    {
        foreach (var item in node.EnumerateArray()) CheckFields(item);
    }
    else if (node.ValueKind == JsonValueKind.Object)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in node.EnumerateObject())
        {
            if (!keys.Add(field.Name)) throw new ArgumentException($"Duplicate field: {field.Name}");
            CheckFields(field.Value);
        }
    }
}

static object Analyze(JsonElement input, string directory)
{
    int stationCount = input.GetProperty("stationCount").GetInt32();
    if (stationCount is < 1 or > 50)
        throw new ArgumentException("stationCount must be between 1 and 50.");
    var ids = new HashSet<string>(StringComparer.Ordinal);
    var jobs = input.GetProperty("jobs").EnumerateArray().Select((row, index) =>
    {
        string id = RequiredText(row, "id");
        int ready = row.GetProperty("readyMinute").GetInt32();
        int due = row.GetProperty("dueMinute").GetInt32();
        int duration = row.GetProperty("durationMinutes").GetInt32();
        if (ready < 0 || due < ready || duration <= 0 || !ids.Add(id))
            throw new ArgumentException("Use unique job IDs, due minutes on or after readiness, and positive durations.");
        return new Job(id, ready, due, duration, index);
    }).OrderBy(job => job.Ready).ToArray();

    var stations = new PriorityQueue<int, (long Free, int Station)>();
    for (int station = 1; station <= stationCount; station++)
        stations.Enqueue(station, (0L, station));
    var waiting = new PriorityQueue<Job, (int Due, int Ready, int Index)>();
    var assignments = new List<Assignment>(jobs.Length);
    int next = 0;
    long dispatchMinute = 0;
    while (assignments.Count < jobs.Length && stations.TryDequeue(out int station, out var available))
    {
        long start = Math.Max(available.Free, dispatchMinute);
        if (waiting.Count == 0 && next < jobs.Length)
            start = Math.Max(start, jobs[next].Ready);
        dispatchMinute = start;
        while (next < jobs.Length && jobs[next].Ready <= start)
        {
            var candidate = jobs[next++];
            waiting.Enqueue(candidate, (candidate.Due, candidate.Ready, candidate.Index));
        }
        Job job = waiting.Dequeue();
        long finish = start + job.Duration;
        assignments.Add(new Assignment(job.Id, station, job.Ready, job.Due, start, finish,
            start - job.Ready, Math.Max(finish - job.Due, 0L)));
        stations.Enqueue(station, (finish, station));
    }
    return new { stationCount, longestWaitMinutes = assignments.Select(job => job.WaitMinutes).DefaultIfEmpty().Max(),
        jobCount = assignments.Count, lateCount = assignments.Count(row => row.LateMinutes > 0),
        totalLateMinutes = assignments.Sum(row => row.LateMinutes),
        lastFinishMinute = assignments.Count == 0 ? 0 : assignments.Max(row => row.FinishMinute), assignments };
}

sealed record Job(string Id, int Ready, int Due, int Duration, int Index);
sealed record Assignment(string Id, int Station, int ReadyMinute, int DueMinute, long StartMinute,
    long FinishMinute, long WaitMinutes, long LateMinutes);
