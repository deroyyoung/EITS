# Instructor rubric: LACP member failure and recovery

For the [classroom lab](../labs/lacp-member-failure-lab.md) and its lab file, [lacp-member-failure.eits.json](../labs/lacp-member-failure.eits.json). Don't share this page with learners.

Every output below was produced by EITS on `main`. The test `LACP lab: passive/passive fault, bundle and connectivity before, during and after a member failure, saved and variants` checks it.

## The fault and the fix

Both switches have Gi1/0/1–2 in channel group 1 in **LACP passive** mode, saved. Two passive ends never start negotiation, so both members are suspended and nothing crosses the uplink.

Every member of a group shares one mode, so ACC-SW02 refuses to change just one port:

```text
ACC-SW02(config-if)# channel-group 1 mode active
Port-channel1 uses LACP passive. Every member port needs the same mode.
```

**Fix on ACC-SW02:**

```text
interface Gi1/0/1
no channel-group
interface Gi1/0/2
no channel-group
interface Gi1/0/1
channel-group 1 mode active
interface Gi1/0/2
channel-group 1 mode active
end
copy running-config startup-config
```

CORE-SW01 stays passive. One active end is enough.

## Checked evidence

**Before**, on both switches:

```text
1      Po1(SD)       LACP      0 Gb/s    Gi1/0/1(s) Gi1/0/2(s)
  Gi1/0/1  suspended: both ends are LACP passive, so neither starts negotiation
  Gi1/0/2  suspended: both ends are LACP passive, so neither starts negotiation
Gi1/0/1     Disb DIS 20000     128.1    P2p
Gi1/0/2     Disb DIS 20000     128.2    P2p
```

`ACC-SW02# show etherchannel detail` starts with `Port-channel1  LACP passive  down  partner CORE-SW01 Po1  capacity 0 Gb/s`. Both PCs get `FAIL  PCn: ARP for 10.10.10.10 got no reply.` **Grade:** `0 / 2`.

**Fixed**, on both switches:

```text
1      Po1(SU)       LACP      2 Gb/s    Gi1/0/1(P) Gi1/0/2(P)
```

- ACC-SW02's detail shows `Port-channel1  LACP active  up  partner CORE-SW01 Po1  capacity 2 Gb/s`.
- CORE-SW01's detail shows `LACP passive  up … capacity 2 Gb/s`.
- `ACC-SW02# show spanning-tree` shows one port: `Po1         Root FWD 10000     128.1    P2p`. CORE-SW01 is the root bridge, so `Po1` is ACC-SW02's **root port**. Every STP cost in this rubric is this ACC-SW02 root-port line; CORE-SW01's `Po1` is a designated port and is not marked.
- Both pings pass: `PASS  SRV01 replied from 10.10.10.10.` The trace shows the hop `CORE-SW01 [VLAN 1, Po1]`.
- **Grade:** `2 / 2`.

**During** (either member shut on ACC-SW02), on both switches:

```text
1      Po1(SU)       LACP      1 Gb/s    Gi1/0/1(D) Gi1/0/2(P)      (Gi1/0/1 shut)
1      Po1(SU)       LACP      1 Gb/s    Gi1/0/1(P) Gi1/0/2(D)      (Gi1/0/2 shut)
```

- The detail lists the shut port as `down` and the other as `bundled`.
- On ACC-SW02: `Po1         Root FWD 20000     128.1    P2p`. The cost doubles because the bandwidth halves.
- Both pings still pass, and **Grade** stays `2 / 2`.

**After** (`no shutdown`): back to `Po1(SU) … 2 Gb/s … Gi1/0/1(P) Gi1/0/2(P)` and ACC-SW02 cost `10000`. The bundle survives `reload confirm` (because it was saved) and save and reopen.

## Two different saves

- **Switch startup save.** `copy running-config startup-config` on ACC-SW02 writes the switch's startup-config. Only this survives `reload`. Proof: `show startup-config` on ACC-SW02 lists `channel-group 1 mode active` on Gi1/0/1 and Gi1/0/2.
- **Lab file save.** **Save** in EITS writes the whole lab, including each switch's running-config *and* its separate startup-config. EITS has no Save As, so learners work on a copy.

Saving the lab does not copy running-config to startup-config. A learner who fixes ACC-SW02, skips `copy running-config startup-config` and saves the lab reopens to `2 / 2`, but `show startup-config` still says `passive` and `reload confirm` brings the fault back (`0 / 2`). The test pins this case. **Reopening the lab is not proof that the switch was saved**; mark item 6 from `show startup-config` or a reload.

*Extra:* both members shut together give `Po1(SD) … 0 Gb/s … Gi1/0/1(D) Gi1/0/2(D)`, and Grade drops to `0 / 2`. That's a good discussion point, but it isn't required.

### Model answers

1. LACP forms a bundle only when at least one end is **active**. Both ends were passive, so each waited for the other.
2. A port-channel has one mode for all its members. You must take the ports out of the group, then rejoin them in the new mode.
3. Capacity fell from 2 to 1 Gb/s, and the STP cost of `Po1` rose from 10000 to 20000. The port-channel stayed up (`SU`), stayed a single STP port that kept forwarding, and both PCs kept connectivity.
4. Without a bundle, spanning tree would block all but one parallel cable. Only one would carry traffic, and a failure would need STP reconvergence. A bundle uses both cables as one port, and loses only capacity when a member fails.

## What Grade checks, and what it cannot

| Grade line | Before | Fixed | One member down | Both down |
| --- | --- | --- | --- | --- |
| PC01 reaches SRV01 over IPv4 | TODO | PASS | PASS | TODO |
| PC02 reaches SRV01 over IPv4 | TODO | PASS | PASS | TODO |

**Grade can't see the bundle.** Mark these from the learner's evidence and their saved file:
- both members bundled at the end, at 2 Gb/s;
- whether the change was saved;
- whether CORE-SW01 was changed.

## Rubric (20 points)

| # | Pts | Objective | Evidence | Grade covers it? |
| --- | --- | --- | --- | --- |
| 1 | 3 | Before: fault evidence | `SD`, `(s)` members, the passive reason, failed pings | **No: manual evidence** |
| 2 | 3 | Correct fix on ACC-SW02 | ACC-SW02 `LACP active`, CORE-SW01 unchanged and passive | Connectivity only |
| 3 | 2 | Explains the refusal | Answer 2 | **No: manual evidence** |
| 4 | 4 | During: both failures recorded | `SU`, 1 Gb/s, the correct `(D)` member, ACC-SW02 `Po1` cost 20000, pings pass, for **each** member | **No: manual evidence** (Grade stays 2 / 2) |
| 5 | 3 | After: recovery recorded | `SU`, 2 Gb/s, both `(P)`, ACC-SW02 `Po1` cost 10000 | **No: manual evidence** |
| 6 | 2 | Switch saved, and both members up at the end | ACC-SW02 `show startup-config` shows `mode active`; survives `reload confirm`; reopened file: both `(P)` | **No: check by hand** |
| 7 | 3 | Answers 1, 3 and 4 | Model answers above | **No: written** |

## Variants

Each row is a learner file the test builds and grades.

| What the learner did | Grade | Telling evidence | Mark |
| --- | --- | --- | --- |
| **Fixed, saved, both members up** | 2 / 2 | Both `(P)`, 2 Gb/s, survives reload | 20 (minus written gaps) |
| Fixed, **not saved** | 2 / 2, then 0 / 2 after `reload confirm` | Startup-config still passive | Item 6 scores 0 |
| Fixed, switch **not saved**, lab file saved and reopened | 2 / 2 on reopen, then 0 / 2 after `reload confirm` | `show startup-config` still shows `mode passive` | Item 6 scores 0 |
| Left a member shut after the drill | 2 / 2 | `1 Gb/s … Gi1/0/2(D)` | Item 6 scores 0 |
| Removed the channel group on ACC-SW02 entirely | 0 / 2 | `No port-channels.` on ACC-SW02. CORE-SW01: `suspended: ACC-SW02's port is not in a channel group` | Item 2 scores 0 |
| Used `mode on` on ACC-SW02 | 0 / 2 | `suspended: mode mismatch: static on here, LACP passive on CORE-SW01` | Item 2 scores 0 |
| Set CORE-SW01 to active instead | 2 / 2 | CORE-SW01 detail shows `LACP active  up` | Rule broken: item 2 scores 1 at most |

## Windows hosts

If learners ask about servers: Windows **NIC Teaming** (LBFO) in LACP mode needs a matching switch port-channel like this one. Hyper-V **Switch Embedded Teaming (SET)** is switch-independent only, so its switch ports are *not* configured as a port-channel. EITS models neither.

## Hints

The Guided file has five hints, in this order:
1. read the summary flags;
2. use `detail` for the reason;
3. one end must be active;
4. how to run the shutdown drill;
5. save ACC-SW02.

## Resetting

Learners work on a File Explorer copy (EITS has no Save As). The Guided/No Hints selector only hides hints; for a file with no hints at all, use **Lab Builder → Export without hints**.

Keep a master copy of `lacp-member-failure.eits.json`. Check its SHA-256 against the repository copy before each class (`Get-FileHash` on Windows, `sha256sum` elsewhere). Hand out copies, never the master.
