# Seeded link timing (first slice)

In the EITS Console, select a PC or server with a cable to a named neighbor:

- `linkprofile SW01 20 5 100` sets the cable in both directions: 20 ms base delay, up to 5 ms above or below it, and 1% configured loss (100 basis points). The peer must have exactly one cable to the selected device.
- `ping 10.60.0.2 -timed 42` sends one offline request and reply attempt. The trace shows each modeled cable's delay and accumulated simulated time, or the particular cable whose configured loss dropped the packet. Repeat with the same seed and saved topology to reproduce it.
- `linkprofile SW01 clear` restores the default, unimpaired cable. Profiles are saved in the lab. Older builds may reject lab files containing timing profiles rather than discard them.

This is an opt-in probe, not a network-wide clock or a speed test: no host sockets, wall-clock waiting, queued traffic, retransmissions, or control-plane timing. Normal ping, grading, and other protocols are unchanged. Delay measures modeled propagation only, not address resolution; when a packet is dropped on a cable, that cable adds no delay. Jitter is sampled independently for each traversal; use the elapsed times from different fixed seeds to observe variation.
