# Network services: web and email

Both services run on a simulated server and are reached from the PC desktop's **Browser** and **Email** apps. Traffic follows the lab's DNS, routing and firewall rules. Nothing leaves the simulation.

## Web (HTTP)
**Publish:** select the server → inspector **Server / PC** → **Publish HTTP home page** → **Page title (1–80 characters)** and **Plain text (1–256 characters)** → **Apply**.
- One plain-text home page per server, on simulated HTTP port 80. No HTTPS, scripts or real websites.
- **Image:** after publishing, **Import PNG for home page** attaches one PNG (up to 512 × 512 pixels and 1 MiB on disk; all images in a lab together up to 2 MiB decoded). The browser loads it with a second request and you can open `/image` directly. **Replace home page PNG** / **Remove home page image** manage it. The image is stored in the lab file as pixels, so the original file is not needed.
- **Stop simulated HTTP** removes the page and image (asks first when an image is attached).
- **Browse:** on a PC, **Browser** → `http://10.77.30.10/` or a DNS name with an A record. `/missing` gives `HTTP 404`. If a name has several addresses the browser tries up to 16 and stops at the first HTTP response.
- **Firewalls:** allow `Http` both ways, plus `Dns` both ways for names.

## Email (SMTP/POP3-style)
**Set up:** select the server → **Server / PC** → **Set up simulated mail** with a lab domain such as `corp.test` → **Apply**. Then **Assign a lab mailbox to a PC** (PC device name, mailbox name before `@`). Each PC can have one mailbox per mail server.
- **Send:** PC **Email** → mail server (IP or lab DNS name), **To** `bob@corp.test`, **Subject** (up to 80), **Message** (up to 512) → **Send lab mail**.
- **Receive:** the recipient PC → same server → **Refresh inbox** (newest first). Messages are plain text and stay after reading. The newest 20 per mailbox are kept when you save.
- **Stop simulated mail** / **Start simulated mail** keeps inboxes but blocks access. Deleting a PC removes its mailboxes.
- **Firewalls:** `Smtp` both ways for sending, `Pop3` both ways for the inbox, and `Dns` if you use a name.
- Not simulated: real accounts, attachments, relay between servers, anything outside the lab.

Practice both in [Tutorial 05](../tutorials/05-services-lab.md).
