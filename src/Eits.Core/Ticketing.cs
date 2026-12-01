using System.Text.Json.Serialization;

namespace Eits.Core;

public enum TicketStatus { New, InProgress, Resolved, Closed }
public enum TicketPriority { Low, Medium, High, Critical }
public sealed record TicketNote(DateTimeOffset Time, string Author, string Text);

/// <summary>One help desk ticket stored inside the lab file. It is never sent anywhere.</summary>
public sealed class LabTicket
{
    [JsonRequired] public int Number { get; init; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Name of the affected device when the ticket was opened. A text snapshot, not a link.</summary>
    public string Device { get; set; } = "";
    [JsonRequired] public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    [JsonRequired] public TicketStatus Status { get; set; } = TicketStatus.New;
    public DateTimeOffset Opened { get; init; }
    public List<TicketNote> Notes { get; init; } = [];
    public string Resolution { get; set; } = "";
    /// <summary>Marks the seeded practice incident; identity does not depend on the title.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Sample { get; init; }
    [JsonIgnore] public bool IsOpen => Status is TicketStatus.New or TicketStatus.InProgress;
    [JsonIgnore] public string Summary => $"#{Number}  {Priority}  {Label(Status)}  {Title}";
    public static string Label(TicketStatus status) => status == TicketStatus.InProgress ? "In progress" : status.ToString();
}

/// <summary>Lab-local ticket queue: open, investigate, resolve and close. No accounts, notifications or services.</summary>
public sealed class TicketDesk(LabState lab)
{
    public const int MaxTickets = 50, MaxNotes = 50, TitleMax = 80, DescriptionMax = 1000, NoteMax = 500,
        ResolutionMax = 500, AuthorMax = 32, DeviceMax = 64, FirstNumber = 1001, MaxNumber = 999_999;
    /// <summary>Prefix of the note that keeps a reopened ticket's full previous resolution.</summary>
    public const string ReopenPrefix = "Reopened. Previous resolution: ";
    /// <summary>Stored notes may hold a full resolution plus the reopen prefix; typed notes stay within <see cref="NoteMax"/>.</summary>
    static readonly int StoredNoteMax = NoteMax + ReopenPrefix.Length;
    public const string SampleTitle = "User cannot open the help desk portal";

    public IReadOnlyList<LabTicket> Queue => lab.Tickets ?? [];

    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static bool Text(string? value, int max, bool multiline) => !string.IsNullOrWhiteSpace(value) && value.Length <= max &&
        value.All(c => !char.IsControl(c) || multiline && c is '\r' or '\n' or '\t');

    public LabTicket Get(int number) =>
        Queue.FirstOrDefault(t => t.Number == number) ?? throw new InvalidOperationException($"Ticket #{number} was not found.");

    public LabTicket Open(string title, string description, TicketPriority priority, string device = "") =>
        Create(title, description, priority, device, sample: false);

    LabTicket Create(string title, string description, TicketPriority priority, string device, bool sample)
    {
        title = title.Trim(); description = description.Trim(); device = device.Trim();
        Need(Enum.IsDefined(priority), "Choose a ticket priority.");
        Need(Text(title, TitleMax, false), $"Enter a ticket title of 1–{TitleMax} characters on one line.");
        Need(Text(description, DescriptionMax, true), $"Describe the issue in 1–{DescriptionMax} characters.");
        Need(Queue.Count < MaxTickets, $"This lab already has the {MaxTickets}-ticket maximum.");
        if (device.Length > 0)
            device = (lab.Find(device) ?? throw new InvalidOperationException("Affected device not found in this lab.")).Name;
        var ticket = new LabTicket
        {
            Number = NextNumber(),
            Title = title, Description = description, Device = device, Priority = priority, Opened = DateTimeOffset.Now,
            Sample = sample
        };
        (lab.Tickets ??= []).Add(ticket);
        lab.Log("Tickets", $"Opened #{ticket.Number} ({priority}): {title}");
        return ticket;
    }

    /// <summary>Next number after the highest in use, or the lowest free in-range number once the top is reached.</summary>
    int NextNumber()
    {
        if (Queue.Count == 0) return FirstNumber;
        var next = Queue.Max(t => t.Number) + 1;
        if (next <= MaxNumber) return next;
        var used = Queue.Select(t => t.Number).ToHashSet();
        // At most MaxTickets numbers are in use, so a free number from FirstNumber upward always exists.
        return Enumerable.Range(FirstNumber, MaxNumber - FirstNumber + 1).First(n => !used.Contains(n));
    }

    /// <summary>Seeds one realistic incident for practice. Works in any lab and changes nothing else.
    /// Only one sample may be active (not closed) at a time.</summary>
    public LabTicket OpenSample()
    {
        Need(Queue.All(t => !t.Sample || t.Status == TicketStatus.Closed),
            "The sample incident is already in this queue. Close it before loading another copy.");
        var pc = lab.Devices.FirstOrDefault(d => d.Kind == DeviceKind.Computer)?.Name ?? "";
        return Create(SampleTitle,
            "A user reports the internal help desk portal will not load. Coworkers on the same floor can reach it. " +
            "Confirm the scope, check addressing, name resolution and connectivity from the affected PC, record each finding " +
            "as a note, then resolve the ticket with a summary of the cause and fix.",
            TicketPriority.High, pc, sample: true);
    }

    public void Start(int number)
    {
        var t = Get(number);
        Need(t.Status == TicketStatus.New, $"#{number} is {TicketDesk.Describe(t.Status)}; only a new ticket can be started.");
        t.Status = TicketStatus.InProgress;
        lab.Log("Tickets", $"#{number} in progress.");
    }

    public void SetPriority(int number, TicketPriority priority)
    {
        var t = Get(number);
        Need(Enum.IsDefined(priority), "Choose a ticket priority.");
        Need(t.IsOpen, $"#{number} is {Describe(t.Status)}; reopen it to change the priority.");
        if (t.Priority == priority) return;
        t.Priority = priority;
        lab.Log("Tickets", $"#{number} priority set to {priority}.");
    }

    /// <summary>Adds an investigation note. Noting a new ticket starts work on it.</summary>
    public TicketNote AddNote(int number, string author, string text)
    {
        var t = Get(number);
        author = author.Trim(); text = text.Trim();
        Need(t.IsOpen, $"#{number} is {Describe(t.Status)}; reopen it to add notes.");
        Need(Text(author, AuthorMax, false), $"Enter an author name of 1–{AuthorMax} characters.");
        Need(Text(text, NoteMax, true), $"Enter a note of 1–{NoteMax} characters.");
        Need(t.Notes.Count < MaxNotes, $"#{number} already has the {MaxNotes}-note maximum.");
        var note = new TicketNote(DateTimeOffset.Now, author, text);
        t.Notes.Add(note);
        if (t.Status == TicketStatus.New) t.Status = TicketStatus.InProgress;
        lab.Log("Tickets", $"#{number} note added by {author}.");
        return note;
    }

    public void Resolve(int number, string summary)
    {
        var t = Get(number);
        summary = summary.Trim();
        Need(t.IsOpen, $"#{number} is already {Describe(t.Status)}.");
        Need(Text(summary, ResolutionMax, true), $"Enter a resolution summary of 1–{ResolutionMax} characters.");
        t.Resolution = summary;
        t.Status = TicketStatus.Resolved;
        lab.Log("Tickets", $"#{number} resolved.");
    }

    /// <summary>Returns a resolved ticket to work. The earlier resolution is kept as a note.</summary>
    public void Reopen(int number, string author)
    {
        var t = Get(number);
        Need(t.Status == TicketStatus.Resolved, $"#{number} is {Describe(t.Status)}; only a resolved ticket can be reopened.");
        author = author.Trim();
        Need(Text(author, AuthorMax, false), $"Enter an author name of 1–{AuthorMax} characters.");
        Need(t.Notes.Count < MaxNotes, $"#{number} already has the {MaxNotes}-note maximum.");
        t.Notes.Add(new(DateTimeOffset.Now, author, ReopenPrefix + t.Resolution)); // the full summary is kept
        t.Resolution = "";
        t.Status = TicketStatus.InProgress;
        lab.Log("Tickets", $"#{number} reopened by {author}.");
    }

    public void Close(int number)
    {
        var t = Get(number);
        Need(t.Status == TicketStatus.Resolved, $"#{number} is {Describe(t.Status)}; resolve it before closing.");
        t.Status = TicketStatus.Closed;
        lab.Log("Tickets", $"#{number} closed.");
    }

    static string Describe(TicketStatus status) => LabTicket.Label(status).ToLowerInvariant();

    internal static bool Valid(List<LabTicket>? tickets) => tickets is null ||
        tickets.Count <= MaxTickets && tickets.All(t => t is not null &&
            t.Number is >= 1 and <= MaxNumber && Text(t.Title, TitleMax, false) && Text(t.Description, DescriptionMax, true) &&
            t.Device is not null && t.Device.Length <= DeviceMax && !t.Device.Any(char.IsControl) &&
            Enum.IsDefined(t.Priority) && Enum.IsDefined(t.Status) && t.Opened != default &&
            t.Resolution is not null && (t.IsOpen ? t.Resolution.Length == 0 : Text(t.Resolution, ResolutionMax, true)) &&
            t.Notes is not null && t.Notes.Count <= MaxNotes &&
            t.Notes.All(n => n is not null && n.Time != default && Text(n.Author, AuthorMax, false) && Text(n.Text, StoredNoteMax, true)))
        && tickets.Select(t => t.Number).Distinct().Count() == tickets.Count
        && tickets.Count(t => t.Sample && t.Status != TicketStatus.Closed) <= 1;
}
