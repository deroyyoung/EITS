# Design: a DNS-result Lab Builder goal

Status: **design only**. Nothing in this change alters code or lab files. The Core implementation is a separate draft stacked on this one.

## The problem

Lab Builder has three goal kinds: IPv4 reachability, IPv6 reachability and domain membership. None of them checks name resolution. In the [DNS or connectivity lab](../labs/dns-or-connectivity-lab.md), that gives a false pass. A learner who fixes only HR-PC01's gateway reaches **3 / 3**, while ACC-PC01 still gets `DNS: No unique simulated DNS server at that address.` The [answer key](../instructor/dns-or-connectivity-answer-key.md) marks the DNS repair by hand to cover the gap.

## The goal

> **ACC-PC01 resolves intranet.corp.test to WEB01**

| Part | Value | Stored as |
| --- | --- | --- |
| Kind | `ResolveName`, **appended** to `GoalKind` after `DomainMembership` | `"Kind": "ResolveName"` |
| Source | The client that does the lookup: a Computer or Server | `Source` (device ID, as today) |
| Target | The device that should own the answer | `Target` (device ID, as today) |
| Name | The DNS name to look up | New optional `Name` on `LabGoal` |

```csharp
public enum GoalKind { ReachIPv4, ReachIPv6, DomainMembership, ResolveName }
public sealed record LabGoal(GoalKind Kind, Guid Source, Guid Target,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null);
```

`Describe` reads: `ACC-PC01 resolves intranet.corp.test to WEB01`.

### Why a target device and not an IP literal

The expected answer is **any address configured on the target device**. That means every adapter's IPv4 or IPv6 address, including ports whose cable is down (`NetworkEngine.Adapters`). Compared with storing an expected IP:

- The goal says what the ticket means ("the intranet name must point at the intranet server"), not a number that the author has to keep in sync.
- If an author re-addresses WEB01 and updates the record, the goal still means the same thing.
- A record that points at a different device fails, even if that device answers on the same subnet. This is the "correct name, wrong IP" case.
- The existing `Source`/`Target` shape, device checks and Lab Builder pickers all still work.

## Pass rule

`Grade` builds a `WindowsServices` for the lab and calls the same `Resolve(client, name)` that `nslookup` and the browser use. The goal passes only when **all** of these hold:

1. The source device exists, is a Computer or Server, and is online.
2. The target device exists. It does **not** need to be online, because a DNS answer doesn't involve the target.
3. The client has a DNS server address configured.
4. Exactly one online simulated server with DNS enabled owns that address. This is the rule `Resolve` already applies.
5. DNS traffic from the client reaches that server: routing, gateways, VLANs, ACLs and firewall rules all apply, as they do for `nslookup`.
6. The server has **at least one** record for the name, matched without case.
7. **Every** record returned for the name points at an address configured on the target. Addresses are compared as parsed IPs, so `2001:db8::1` and `2001:DB8:0::1` are equal.

Rule 7 makes a stale extra record (round-robin to a dead server) a failure. That matches the help-desk symptom, where some lookups go to the wrong server.

## No-result handling

`Grade` never throws for a lab-state problem. Each failure is a `TODO` line, so **Grade** and the Lab Builder preview always produce a full report.

| Situation | What `nslookup` shows | Goal |
| --- | --- | --- |
| Source missing, offline, or not a Computer or Server | — | TODO |
| Target device deleted | — | TODO. `Describe` shows `(missing device)`, as it does for other kinds. |
| No DNS server configured on the client | `Configure the client DNS server address.` | TODO |
| Address isn't a unique online DNS server | `No unique simulated DNS server at that address.` | TODO |
| Server unreachable (route, gateway, ACL, firewall) | `The configured DNS server is unreachable.` | TODO |
| No record for the name (NXDOMAIN equivalent) | empty result | TODO |
| A record points at another device | `name → wrong address` | TODO |
| Several records, one wrong | both lines | TODO |
| Every record points at the target | `name → target address` | **PASS** |

Only `InvalidOperationException` from `Resolve` is treated as "no result". Any other exception is a bug and should surface in tests.

## Validation

`LabBuilder.Valid` and `Check` add these rules:

| Rule | Why |
| --- | --- |
| `ResolveName` needs a `Name` where `Uri.CheckHostName(Name) == Dns`, ≤ 253 characters, with no control characters | The same host-name rule `AddRecord` uses. Rejects IP literals and junk. |
| Every other kind must have `Name == null` | One encoding per goal. Stops an unused `Name` from making two identical reachability goals "distinct". |
| `ResolveName` source must be a Computer or Server; target can be any non-switch device | Only clients have a DNS client setting. A router interface is a valid answer. |
| Goals stay distinct by record equality, which now includes `Name` | Two lookups from the same PC to the same server under different names are allowed. |

## Compatibility with older labs

| Case | Result |
| --- | --- |
| A lab saved before this change | Loads unchanged. There's no `Name` property, so it's `null`, and every existing kind stays valid. |
| Re-saving an older lab | **Byte-identical**. `Name` is omitted when null, so no `"Name": null` is added to every goal. |
| How it's tested | A fixture captured with the pre-feature Core (`tests/Eits.Tests/Fixtures/pre-dns-goal/`) holds every older goal kind and a learner fault, and is pinned by hash. Shipped classroom labs aren't treated as legacy input, because later ones may use this goal. |
| Duplicate goals | Two `ResolveName` goals with the same client and target whose names differ only by case are one check, so they're refused as duplicates. This matches the lookup, which ignores case. |
| `SchemaVersion` | Stays `1`. Bumping it would make every older EITS build refuse every new lab, even labs with no DNS goal. |
| A lab with a `ResolveName` goal, opened in an **older** EITS | Refused on open. The strict enum reader throws `Unsupported GoalKind value.`, and the desktop shows the open error. The older build never mis-grades it or silently drops the goal. |
| A learner copy (`LearnerCopy`) | `c with { Goals = [..c.Goals] }` keeps `Name`. Covered by a save and reopen test. |
| Desktop Lab Builder window | Keeps loaded goals as records, so a `ResolveName` goal survives Apply, Save draft and Export, and `Describe` lists it. The *Goal type* box still has three items, and it maps by index, so appending the enum value doesn't shift the existing items. Authoring a DNS goal in the window needs a fourth item and a name box. That's WPF work, left to the UI owner. Until then, authors add the goal through Core, from a test or generator. |

## What the goal does **not** prove

- **That the page opens.** HTTP to the target is a separate path. Pair the goal with *reaches WEB01 over IPv4*. Browser success itself still isn't a goal.
- **Which DNS server answered.** A learner could point the client at a different DNS server that happens to hold the right record. Rule 4 only requires a unique server. If a ticket forbids changing servers, keep the "nothing else changed" check in the rubric. A future `Via` device would be a new field.
- **That the client's setting will last.** It grades the lab as it stands. The save and reopen check stays in the rubric.
- **Real DNS behaviour.** EITS has no TTLs, caching, recursion, forwarders, CNAME chains, reverse lookups, search suffixes or record types. A "record" is a name and an address.
- **Anything on the real network.** Resolution is simulated inside the lab file. No packet leaves the machine.

## Using it in the DNS lab (follow-up, after review)

If the goal ships, the DNS lab would add two goals: *ACC-PC01 resolves intranet.corp.test to WEB01* and *HR-PC01 resolves intranet.corp.test to WEB01*. Expected grades:

| State | Grade now | With the DNS goals |
| --- | --- | --- |
| At start | 1 / 3 | 1 / 5. ACC's DNS address is wrong, and HR can't reach the DNS server. |
| HR fixed only (the false pass) | **3 / 3** | **4 / 5**: ACC's lookup still fails |
| Both fixed | 3 / 3 | 5 / 5 |

That's a lab-file and answer-key change, made only after the Core goal is reviewed. The exported file is regenerated from Lab Builder or the generator, not hand-edited. The Core draft tests these numbers against an in-memory copy and leaves the shipped file unchanged.

## Alternatives considered

| Option | Rejected because |
| --- | --- |
| Store an expected IP string | It's a second source of truth that drifts on re-addressing. It can't express "owned by WEB01". |
| Make `Target` the DNS server, and store the expected IP | It mixes "who answers" with "what the answer is". The common ticket cares about the answer. |
| `SchemaVersion: 2` | Every older build would refuse every new save, including labs with no DNS goal. |
| A fixed-name goal kind per lab | Doesn't generalise, and Lab Builder goals are meant to be author-defined. |
