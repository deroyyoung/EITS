# Tutorial 09: Lab Builder — write your own graded lab

Lab Builder turns a topology into a practice lab with a ticket, automatic grading and optional hints.

## Steps
1. Build a **working** topology (for example [free build C](08-free-build.md#c-router-on-a-stick-routing-between-vlans-15-minutes)) and check it works.
2. **Practice lab** tab → **Lab Builder**.
3. On **Brief**, enter a **Learner title** and a **Help-desk ticket** (shown to learners in both modes). **Next** moves on. **Cancel** or Esc closes and leaves the lab unchanged.
4. On **Goals**, choose a goal type — **IPv4 reachability**, **IPv6 reachability** or **Domain membership** — pick the source and target devices, and click **Add goal**. The **Live grade** panel lists each goal as **PASS** or **TODO** as soon as you add or remove it. On a working topology every goal should pass. That check does not change the lab.
5. **Next** to **Hints**. Optional: add up to five guided hints, one per line, smallest nudge first. Enter in the hint box starts a new line; it does not skip the step.
6. **Next** to **Review**. Click **Apply to current lab**, then **Save** your authoring copy from the main window.
7. Break something on purpose (disable a cable, remove a gateway) so at least one goal fails.
8. Open **Lab Builder** again. The live grade shows the failure. On **Review**, choose **Export with hints** or **Export without hints**. Export writes a separate learner file and does not change your current lab. The learner file contains the current (broken) topology but not your event history or ticket queue. **Export without hints** leaves the hint text out of the file entirely.
9. Test it: **Open** the exported file, read the ticket in **Practice lab**, fix it, and **Grade**. If the file has hints, choose **Guided** in the hint selector and click **Reveal next hint**. **No Hints** and **Guided** grade the same way.

> **Screenshot placeholder (to be captured after the UI redesign):** Lab Builder window with two goals.
