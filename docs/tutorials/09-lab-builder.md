# Tutorial 09: Lab Builder — write your own graded lab

Lab Builder turns a topology into a practice lab with a ticket, automatic grading and optional hints.

## Steps
1. Build a **working** topology (for example [free build C](08-free-build.md#c-router-on-a-stick-routing-between-vlans-15-minutes)) and check it works.
2. **Practice lab** tab → **Lab Builder**.
3. Enter a **Learner title** and a **Help-desk ticket** (shown to learners in both modes).
4. Under **PASS CRITERIA** choose a goal type — **IPv4 reachability**, **IPv6 reachability** or **Domain membership** — pick the source and target devices, and click **Add goal**. Add as many as you need.
5. Click **Check current lab**. Every goal should pass on the working topology.
6. Optional: add up to five **guided hints**, one per line, smallest nudge first.
7. Click **Apply to current lab**, then **Save** your authoring copy.
8. Break something on purpose (disable a cable, remove a gateway) so at least one goal fails.
9. Open **Lab Builder** again and choose **Export with hints** or **Export without hints**. Export writes a separate learner file and does not change your current lab. The learner file contains the current (broken) topology but not your event history or ticket queue. **Export without hints** leaves the hint text out of the file entirely.
10. Test it: **Open** the exported file, read the ticket in **Practice lab**, fix it, and **Grade**. If the file has hints, choose **Guided** in the hint selector and click **Reveal next hint**. **No Hints** and **Guided** grade the same way.

> **Screenshot placeholder (to be captured after the UI redesign):** Lab Builder window with two goals.
