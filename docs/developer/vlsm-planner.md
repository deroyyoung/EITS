# VLSM planner design (#46)

**Status:** design only. Nothing in this change adds code, UI or a lab. It defines the planner a later Core-only change implements. That change has tests, but no topology edits, WPF or automatic application.

**What the planner does:** given one IPv4 block and a list of segments with host counts, it returns one non-overlapping subnet per segment. It does this deterministically and offline. The output is advice for an author or learner. It never changes a lab.

## 1. Input

```text
Base:      10.20.0.0/22
Segments:  Staff     120 hosts   LAN
           Servers    20 hosts   LAN
           Guest      50 hosts   LAN
           RTR1-RTR2   2 hosts   Point-to-point
           RTR1-ID     1 host    Host route
```

| Field | Rule | Rejected with |
| --- | --- | --- |
| Base | Dotted IPv4 with a prefix, `a.b.c.d/p`, with `p` from 8 to 31. It must be the network address: no host bits set. | "Use an IPv4 block such as 10.20.0.0/22." / "10.20.1.0/22 has host bits set. Use the network address 10.20.0.0/22." |
| Segments | 1 to 64 segments | "Add at least one segment." / "Plan at most 64 segments at a time." |
| Name | 1 to 40 characters, no control characters, unique without case (`Staff` and `staff` collide), trimmed | "Name every segment." / "Two segments are named Staff." |
| Kind | `LAN`, `Point-to-point` or `Host route` | — |
| Hosts | `LAN`: 1 to 16,777,214. `Point-to-point`: exactly 2. `Host route`: exactly 1. | "Staff needs at least one host." / "A point-to-point link has exactly two hosts." / "A host route has exactly one host." |

**Hosts** means every address the segment needs, *including* its router or gateway addresses. A LAN of 10 PCs behind one router interface is 11 hosts. The planner never adds a gateway on the author's behalf, because whether a segment needs one, or two for a redundant pair, is the author's decision.

There is no free-text input format to parse. Callers pass a typed list, and the UI or a test builds it. That keeps parsing errors out of the planner.

## 2. Block size for each segment

| Kind | Prefix | Usable addresses | Why |
| --- | --- | --- | --- |
| LAN | The longest prefix `p` ≤ /30 with 2^(32−p) − 2 ≥ hosts | 2^(32−p) − 2 (network and broadcast reserved) | Normal subnets. A LAN of 1 or 2 hosts still gets a /30, so it has a network and a broadcast address like any LAN. This matches EITS DHCP scopes, which accept /1–/30 only. |
| Point-to-point | /31 | 2 (both addresses usable, RFC 3021) | Router-to-router links. In EITS today, two routers with `ip address 10.0.0.0 255.255.255.254` and `.1` ping each other, and Address Plan lists `10.0.0.0–10.0.0.1` as usable. |
| Host route | /32 | 1 | A single address held for one device or route target. **Caution:** EITS has no loopback interfaces. A router interface accepts a /32, but a PC with a /32 reports "no usable IPv4 address or route". The planner marks /32 results "for a router interface or route only". |

Examples:

| Hosts (LAN) | Prefix | Usable |
| --- | --- | --- |
| 1–2 | /30 | 2 |
| 3–6 | /29 | 6 |
| 7–14 | /28 | 14 |
| 15–30 | /27 | 30 |
| 31–62 | /26 | 62 |
| 63–126 | /25 | 126 |
| 127–254 | /24 | 254 |
| 255–510 | /23 | 510 |

A segment whose block is larger than the base fails at once: "Staff needs a /23 (510 usable), larger than the base 10.20.0.0/24."

## 3. Deterministic allocation

1. Work out each segment's block size (section 2).
2. Order the segments by **block size, largest first**. Ties keep their **input order**. This is a stable sort, so the same input always gives the same order.
3. Give each segment, in that order, the **lowest** address in the base that is aligned to its block size and doesn't overlap an earlier allocation.
4. The output lists the plan in **address order**. Each row keeps the segment's input position, so a UI can show either order.

Because every block is a power of two and blocks are placed largest first at the lowest aligned address, the allocations are contiguous from the base address with no gaps. Two consequences:
- **Capacity rule:** the plan succeeds **if and only if** the sum of the block sizes is at most the base size. There's no case where the space exists but the order wastes it. The Core tests must check this both ways.
- **Stable output:** the same base and the same list in the same order give identical output, every time and on every machine. The arithmetic is integer only, there's no randomness, and nothing depends on the culture setting. Reordering segments of **different** sizes doesn't change any addresses. Reordering **equal-sized** segments swaps their addresses, which is expected and documented.

For the example in section 1, `10.20.0.0/22` has 1,024 addresses:

| Segment | Hosts | Block | Network | Mask | Usable range | Gateway suggestion | Broadcast | Spare |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Staff | 120 | /25 (128) | 10.20.0.0/25 | 255.255.255.128 | 10.20.0.1–10.20.0.126 | 10.20.0.1 | 10.20.0.127 | 6 |
| Guest | 50 | /26 (64) | 10.20.0.128/26 | 255.255.255.192 | 10.20.0.129–10.20.0.190 | 10.20.0.129 | 10.20.0.191 | 12 |
| Servers | 20 | /27 (32) | 10.20.0.192/27 | 255.255.255.224 | 10.20.0.193–10.20.0.222 | 10.20.0.193 | 10.20.0.223 | 10 |
| RTR1-RTR2 | 2 | /31 (2) | 10.20.0.224/31 | 255.255.255.254 | 10.20.0.224–10.20.0.225 | — | — | 0 |
| RTR1-ID | 1 | /32 (1) | 10.20.0.226/32 | 255.255.255.255 | 10.20.0.226 | — | — | 0 |

**Unallocated:** `10.20.0.227/32`, `10.20.0.228/30`, `10.20.0.232/29`, `10.20.0.240/28`, `10.20.1.0/24`, `10.20.2.0/23`. These are listed as the fewest aligned CIDR blocks, in address order.

**Gateway suggestion** is the first usable address, as a hint only, and only for LANs. Point-to-point and host-route rows have no gateway, broadcast or spare.

## 4. Failure cases

A plan is **all or nothing**. On any failure the planner returns no subnets, only the error, so a half-plan can never be copied into a lab.

| Case | Message (example) |
| --- | --- |
| Base not IPv4 CIDR, prefix outside /8–/31, or host bits set | See section 1 |
| No segments, more than 64, empty, duplicate or invalid names | See section 1 |
| Host count out of range for its kind | See section 1 |
| A single segment is larger than the base | "Staff needs a /23 (510 usable), larger than the base 10.20.0.0/24." |
| **Insufficient space** | "The segments need 1,152 addresses, but 10.20.0.0/22 has 1,024. The first segment that does not fit is Guest (/26)." |
| Arithmetic overflow | Impossible by construction. Host counts are capped, and sums use 64-bit integers. A test sums 64 maximum-size segments. |

Messages name the segment and the numbers, never a stack trace. They use the invariant culture, with `,` as the thousands separator.

## 5. What it does not do

- **No topology changes.** It doesn't create devices, set addresses, add DHCP scopes or routes, or apply anything automatically.
- **It doesn't read the lab.** Existing addresses aren't taken into account. A later step could pass Address Plan's in-use subnets as reserved ranges, but that's out of scope.
- **IPv4 only.** No IPv6.
- **No UI.** Any window, menu item or learner exercise that uses the planner is separate WPF work.
- **No optimization beyond the rule above.** It doesn't try to keep related segments together, leave growth room, or put point-to-point links at the end of the block. Authors can enlarge a segment's host count to reserve room.

## 6. Core shape and test plan for the implementation

Proposed API (Core, no dependencies):

```csharp
public enum VlsmKind { Lan, PointToPoint, HostRoute }
public sealed record VlsmRequest(string Name, int Hosts, VlsmKind Kind = VlsmKind.Lan);
public sealed record VlsmSubnet(int Index, string Name, VlsmKind Kind, int Hosts, string Network, int Prefix, string Mask,
    string FirstUsable, string LastUsable, string? Gateway, string? Broadcast, long Usable, long Spare);
public sealed record VlsmPlan(string Base, IReadOnlyList<VlsmSubnet> Subnets, IReadOnlyList<string> Unallocated);
public static class VlsmPlanner { public static VlsmPlan Plan(string baseCidr, IReadOnlyList<VlsmRequest> segments); } // throws InvalidOperationException with the messages above
```

The tests should cover:
- **Boundaries:**
  - the prefix table in section 2 at every edge (2/3, 6/7, … hosts);
  - 1 and 2 hosts give a /30;
  - point-to-point gives a /31 and a host route gives a /32;
  - the base at /8 and /31;
  - a segment exactly the size of the base.
- **Non-overlap:** every pair of output subnets is disjoint, and the plan plus `Unallocated` exactly covers the base. Check this on the worked example and on a fixed pseudo-random corpus generated from a constant seed in the test, not at run time.
- **Capacity rule:** total = base size succeeds, and total = base size + 1 block fails, with the insufficient-space message.
- **Stable output:** the same input twice gives identical output. Reordering segments of different sizes gives the same addresses. Reordering equal-sized segments swaps only those.
- **Failure cases:** one test per row of section 4, checking that no partial plan is returned.
- **Not wired in:** no `LabState` is involved, and the planner is pure, so it can't edit a topology.
