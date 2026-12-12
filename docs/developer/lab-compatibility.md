# Lab file compatibility matrix

Status: **reference**. This page describes what the current build already does with older and unexpected lab files, and which tests prove it. It adds no schema behavior. Release notes should link here rather than restate it.

## Supported schema

EITS reads and writes **lab schema 1** (`Persistence.CurrentSchema`). Every 0.x build so far has written schema 1. New settings are **additive**: a later build may add settings with default values, and never renames or removes one inside schema 1.

| `SchemaVersion` in the file | Result |
| --- | --- |
| `1` | Opened, if the rest of the file is valid (see [Files that are refused](#files-that-are-refused)) |
| `2` or higher | Refused: *This lab was saved by a newer version of EITS (lab schema N). This version opens schema 1. Update EITS to open it; the file was not changed.* |
| `0` or negative | Refused: *Unsupported lab version or size.* |
| Missing | Read as schema 1, the property's default. Every build has written it, so this only affects hand-made files. |
| Not a number (`"2"`, `null`, `{}`, `[]`, `true`) | Refused with a JSON error |

## The ten historical fixtures

`tests/Eits.Tests/LegacyLabs/` holds ten files, each written by an earlier build's own `Persistence`, run offline (see that folder's README). `LegacyLabFixtures` checks every file:
- it opens, with the expected device count;
- saving keeps **every** setting the file holds, with the same value, checked property by property from the original JSON;
- a second save is identical, and so is saving to a new file and reopening it;
- grading gives the grade that build gave its own file, and changes nothing;
- opening never rewrites the file.

"Features in the file" lists what the JSON actually holds (non-default values), not what the exercise teaches.

| File (`.eits.json`) | Build | Exercise | Devices | Grade then = now (`1` pass) | Features in the file |
| --- | --- | --- | --- | --- | --- |
| `2026-11-30-mvp-office-01-solved` | a591c6f (MVP) | `office-01` | 3 | `111000` | Domain, users, groups, policies, shares, DNS records, DHCP lease, events |
| `2026-11-30-mvp-routing-01-solved` | a591c6f (MVP) | `routing-01` | 5 | `111` | Addressing and cables only, events |
| `2026-11-30-web-connectivity-01` | 5db62c7 | `connectivity-01` | 4 | `000` | DNS records, events |
| `2026-12-01-services-01-solved` | b70196b | `services-01` | 5 | `111111` | Domain, DNS records, web page, mail, firewall rules, events |
| `2026-12-05-services-01` | c6a12cd | `services-01` | 5 | `000001` | Domain, DNS records, mail, events |
| `2026-12-08-pre-routing-first-steps-01` | c2ee142 | `first-steps-01` | 2 | `0000` | Addressing and one cable, events |
| `2026-12-08-pre-routing-branch-outage` | c2ee142 | `branch-outage-01` | 9 | `110000` | 802.1Q trunks, static routes, firewall rules, DNS records, web page, events |
| `2026-12-08-pre-routing-dns-outage-01a` | c2ee142 | `dns-outage-01a` | 3 | `1001` | DNS records, web page, firewall rules |
| `2026-12-08-pre-routing-sales-drive-solved` | c2ee142 | `sales-drive-01` | 3 | `11100` | Domain, users, groups, policies, shares, DNS records, events |
| `2026-12-08-pre-routing-switching-features` | c2ee142 | none (free build) | 6 | not graded | EtherChannel, STP priority and cost, port security, trunks, router subinterfaces with a DHCP helper, static routes, saved startup-configs, DHCP lease, DNS record, events |

Each build's "solved" file is graded as that build graded it, so some don't reach full marks. For the switching lab, `LegacyLabFixtures` also checks that the old features still *run*:
- ping, `nslookup` and a DHCP renew through the relay;
- `show etherchannel summary`, `show spanning-tree`, `show port-security`;
- the router's saved startup-config, with no OSPF in it.

It then adds OSPF to the old lab and checks that the result saves and reopens.

### Other compatibility evidence

| Test | Input | What it proves |
| --- | --- | --- |
| `LegacyFaultCorpus` | The shipped classroom labs in `docs/labs` | Opening, saving, grading, exporting and read-only views never repair a learner's deliberate fault |
| `DnsResultGoal` | `tests/Eits.Tests/Fixtures/pre-dns-goal/all-older-goal-kinds.eits.json`, pinned by hash | A Lab Builder lab written before the `ResolveName` goal loads, grades as before, and re-saves byte-identical |
| `CapstoneGoalCompatibility` | The shipped classroom labs and the pre-DNS-goal fixture | They re-save byte-identical with the capstone goal kinds added. A lab that uses one of those kinds is refused by older builds; see the [compatibility matrix](capstone-goal-checks.md#compatibility-matrix) |
| `DhcpLegacyGateway` | DHCP scopes in the older saved form | Older scopes reopen with their original gateway settings |
| `FutureSchemaRefused` | A current lab edited to schema 2, or given an unknown setting | Refused with an update message; the file on disk is unchanged |
| `InvalidFiles` and the feature tests' "reject malformed files" cases | Structurally valid JSON with bad values | Refused before any lab state is used |

### What the fixtures don't cover

The historical files predate these features, so no file *from an older build* exercises them:
- Lab Builder custom exercises and hints (covered only by the pre-DNS-goal fixture above);
- the ticket queue;
- simulated PC files;
- web images;
- OSPF, static NAT, router ACLs, VRRP and DHCP snooping;
- NTP, Syslog and SNMP.

Each of those has its own save and reopen tests in the current schema, for example `CustomLabFlow`, `Tickets`, `WorkstationDisk`, `WebImageHttp`, `OspfPersistence`, `NatPersistence`, `RouterAclConfigAndFiles`, `VrrpConfigAndFiles`, `DhcpSnoopingConfigAndFiles`, `NtpChain`, `SyslogPersistence` and `SnmpPersistence`. NTP, Syslog and SNMP landed in #130. A lab saves `LabTime` only when it uses them, so labs without them still save byte-identically. Builds from e8866ee (#131) up to, but not including, a88d125 (#130) refuse a lab that has these settings; builds before e8866ee drop them on their next save. When a change touches the file format, capture a new fixture from the last build before the change, as `LegacyLabs/README.md` and the DNS-goal fixture do. Don't hand-edit an old file.

## Files that are refused

`Persistence.Read` only reads. A refused file is never changed, and EITS opens nothing from it. These are the refusals a user can meet:

| Input | Message (start) |
| --- | --- |
| Newer schema | *This lab was saved by a newer version of EITS (lab schema N)…* |
| Schema 1 with a setting this build doesn't know, at any depth | *This lab has a setting this version of EITS does not know ($.Path). It may have been saved by a newer version. Update EITS to open it; the file was not changed.* |
| Larger than 4 MB, or over 2 MiB of decoded web-image pixels | *Lab exceeds the 4 MB limit.* / *This lab can hold up to 2 MiB of decoded image pixels.* |
| Schema 0 or below, missing required lists, or more than 128 devices, 512 cables or 300 log entries | *Unsupported lab version or size.* |
| Bad values in a device, cable, custom exercise, simulated disk or ticket | *Lab contains an invalid device.* (or *cable or log entry*, *custom exercise*, *simulated disk*, *ticket*), *Duplicate device ID or name.*, and similar |
| An enum given as a number or a flag list | A JSON error: *Unsupported … value.* (for example *Unsupported DeviceKind value.*) |
| Not JSON | A JSON error |

**Unknown settings are refused, not dropped.** The current build won't open a lab with a setting it doesn't know, because saving it would lose that setting silently. Builds before e8866ee (#131) ignored unknown settings and dropped them on their next save.

## When to keep an untouched copy

Opening a lab never changes it. **Saving** it in the current build rewrites it in the current form, with any newer settings at their defaults. That form is not guaranteed to open in an older build: no test opens current files in an older one. EITS has no **Save As**: **Save** overwrites the file you opened. So copy the file first (in File Explorer), and open and save the copy, when:
- the file came from an older build that someone still uses, for example a classroom still on that build;
- the file is a reference you may need to compare against, such as an instructor's master copy or a learner submission you are marking. Mark a copy, not the submission;
- the file was refused by this build. Leave it alone and open it with the build that wrote it, or update EITS. Don't edit the JSON to force it open.

Older builds, before e8866ee (#131), silently drop settings they don't know. A lab saved by a newer build and then re-saved by such a build can lose those settings for good.

## Running the checks

```bash
dotnet run --project tests/Eits.Tests -c Release
```

The relevant cases are named in the tables above. The suite runs offline and changes no file in the repository.
