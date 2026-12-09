# Saving and lab files

- **Save** writes the lab to an `.eits.json` file (versioned JSON, schema 1). The first save asks for a name; the default folder is Documents. Later saves overwrite the same file.
- **Open** reads `.eits.json` (or `.json`) files. Malformed or oversized files are refused with a message.
- Labs saved by earlier 0.x builds open and save without losing their settings. A lab saved by a newer EITS, with a higher schema number or a setting this version does not know, is refused with a message asking you to update EITS. It is not opened with that setting dropped, and the file is left as it was.
- `Unsaved` in the title line means there are changes since the last save. If a button would replace the lab, or you close the window, save your work first, or choose **No** to stay in your lab.

## Saved
Devices, positions, cables and port settings, addresses, routes, firewall rules, server roles (domain, users with hashed passwords, groups, OUs, computers, policies, DNS records, DHCP scopes and leases, shares and ACLs), web pages and images, mailboxes (newest 20 messages each), PC files and folders, router/switch startup snapshots, the ticket queue, the event log (newest 300), custom lab goals and hints.

## Not saved
Signed-in sessions (sign in again after reopening), console and terminal transcripts, command history, CLI modes, packet replays, learned ARP entries and open windows.

## Sharing
Lab files can contain fictional passwords (hashed) and whatever text you typed. Use invented data only. For learners, export a file from [Lab Builder](../tutorials/09-lab-builder.md) instead of sharing your authoring copy.
