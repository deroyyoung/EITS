# Labs, grading, tickets and Lab Builder

## Practice labs
| Menu command | Lab name | Exercise id | Objectives | Tutorial |
| --- | --- | --- | --- | --- |
| **Help → Start Here**, Devices rail **Start Here**, or **Labs → First Steps** | First Steps | `first-steps-01` | 4 | [11](../tutorials/11-first-steps-lab.md) |
| **Labs → Sales onboarding** | Sales onboarding | `office-01` | 6 | [04](../tutorials/04-sales-onboarding-lab.md) |
| **Labs → Routing** | Branch routing | `routing-01` | 3 | [00](../tutorials/00-getting-started.md), [01](../tutorials/01-routing-lab.md) |
| **Labs → DNS/DHCP** | DNS and DHCP troubleshooting | `connectivity-01` | 3 | [02](../tutorials/02-dns-dhcp-lab.md) |
| **Labs → Services** | Help desk services | `services-01` | 6 | [05](../tutorials/05-services-lab.md) |
| **Labs → Mapped drive (Sales)** | Sales mapped drive | `sales-drive-01` | 5 | [03](../tutorials/03-drive-lab.md) |
| **Labs → Branch outage** | Branch outage after switch cutover | `branch-outage-01` | 6 | [07](../tutorials/07-branch-outage-lab.md) |
| **Practice lab → Start / replay DNS variant** | Portal DNS outage | `dns-outage-01a` / `-01b` | 4 | [06](../tutorials/06-dns-outage-lab.md) |

Each button loads a fresh, unsolved copy with no file name. The brief appears in **Practice lab**; you can select and copy it.

## Grading
**Grade** checks the current lab and lists `N / M objectives met` with one `PASS` or `TODO` line per objective. Grading:
- is read-only: it never changes the lab;
- checks the real outcome (for example, that a ping actually succeeds through the expected firewall), not which buttons you pressed;
- works on reopened saves;
- says `Free build has no grade. Open a practice lab.` for labs without objectives.

## Tickets
**Tickets** opens this lab's offline queue. See [Tutorial 10](../tutorials/10-tickets.md). Lifecycle: New → In progress → Resolved → Closed (Resolved can be reopened). Saved with the lab.

## Lab Builder (custom labs)
**Practice lab → Lab Builder** opens a stepper: **Brief** (learner title and ticket), **Goals**, **Hints** and **Review**. The step list marks the current page and the pages you have already passed. **Previous** and **Next** move between them. **Cancel** or Esc closes without applying. On **Goals**, each goal is **IPv4 reachability**, **IPv6 reachability** or **Domain membership**. The **Live grade** panel lists every goal as **PASS** or **TODO** as soon as you add or remove one. That check is the same read-only grade as **Grade** and does not change the lab. On **Review**, **Apply to current lab** writes the goals onto this lab, and **Export with hints** or **Export without hints** writes a separate learner file. Learners pick **No Hints** or **Guided** and use **Reveal next hint**; both grade identically. See [Tutorial 09](../tutorials/09-lab-builder.md).

## DNS outage variants
**Start / replay DNS variant** alternates between two faults behind the same ticket (INC-1058). Each start is a new unsaved document, so it never overwrites a saved file.

## Generate Practice Copy (1.1 preview)

From a healthy Lab Builder lab, choose **Labs → Generate Practice Copy…** or use the button in **Practice lab**. Enter a seed to reproduce the exercise, and choose whether to allow guided hints. EITS opens an unsaved troubleshooting copy and leaves the original alone. The first save requires a different filename; after that, you can save changes to the practice copy normally. If the topology has no compatible fault, no copy is opened.
