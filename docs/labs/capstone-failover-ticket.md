# Capstone ticket: WAN outage failover

**Lab file:** [enterprise-capstone-failover.eits.json](enterprise-capstone-failover.eits.json). Open it, then choose **No Hints** or **Guided** in Lab Builder.

Record your evidence on the blank [evidence worksheet](capstone-failover-worksheet.md) as you go.

The network is the [enterprise capstone baseline](README.md#enterprise-capstone-baseline): HQ and two branches joined by an OSPF triangle. Read the baseline's addressing table first.

## The ticket

> **INC-2041.** The carrier reports that the HQ to Branch 1 circuit (HQ-RTR Gi0/1 to BR1-RTR Gi0/0) is down, with no repair time yet. The network was designed so each branch fails over through the other branch, but Branch 1 users cannot reach HQ-SRV01 or Branch 2.

**Your job:** restore Branch 1 over the backup path.

**Rules:**
- The carrier circuit belongs to the carrier. Leave the HQ-RTR to BR1-RTR cable disconnected; re-enabling it is not a repair.
- Change only what the outage exposed. Keep the design: OSPF area 0, the existing router IDs and passive user LANs.
- Save every router you change with `copy running-config startup-config`.

## 1. Record the symptoms

Run these before you change anything and keep the output:

```text
BR1-PC01> ping 10.10.20.10
BR1-PC01> tracert 10.10.20.10
BR1-RTR#  show ip ospf neighbor
BR1-RTR#  show ip route
HQ-RTR#   show ip route
```

You should find that:
- BR1-PC01's ping fails.
- The trace answers at hop 1 (10.20.10.1, BR1-RTR) and then reports **Destination net unreachable**.
- BR1-RTR has no OSPF (`O`) routes.
- HQ-RTR has no route to 10.20.10.0/24.
- HQ-PC01 and BR2-PC01 still reach HQ-SRV01.

The Lab Builder grade starts at 2 / 4.

## 2. Find out why the backup path is not used

With the HQ–BR1 link down, BR1-RTR should still have one OSPF neighbor over the BR1–BR2 link (10.255.0.8/30). Work out why it does not. Use `show ip ospf neighbor`, `show ip ospf interface` and `show running-config` on both ends of that link. Write down the cause in one sentence before you fix it.

## 3. Expected evidence after the repair

With the carrier circuit still down, you should see the following.

**BR1-RTR `show ip ospf neighbor`:** one FULL neighbor, BR2-RTR, over the backup link:

```text
Neighbor ID     State    Address         Interface
3.3.3.3         FULL     10.255.0.10     Gi0/1
```

**BR1-RTR `show ip route`:** HQ networks now cost 3 and go through BR2:

```text
O  10.10.10.0/24 [110/3] via 10.255.0.10, Gi0/1
O  10.10.20.0/24 [110/3] via 10.255.0.10, Gi0/1
O  10.30.10.0/24 [110/2] via 10.255.0.10, Gi0/1
O  10.255.0.4/30 [110/2] via 10.255.0.10, Gi0/1
```

**HQ-RTR `show ip route`** includes `O  10.20.10.0/24 [110/3] via 10.255.0.6, Gi0/2`.

**BR1-PC01 `tracert 10.10.20.10`** passes BR2 and then HQ:

```text
  1    <1 ms    <1 ms    <1 ms  10.20.10.1
  2    <1 ms    <1 ms    <1 ms  10.255.0.10
  3    <1 ms    <1 ms    <1 ms  10.255.0.5
  4    <1 ms    <1 ms    <1 ms  10.10.20.10
```

**BR1-PC01 `ipconfig /renew`** gets 10.20.10.100 again: the DHCP relay to HQ-SRV01 now crosses BR2.

The Lab Builder grade is 4 / 4. Then:
1. Reload the router you changed with `reload confirm`. The routes should come back the same.
2. Save the lab, reopen it, and check again.

## 4. When the carrier restores the circuit

To finish, your instructor may re-enable the HQ–BR1 cable, or ask you to do it once the ticket is closed. The network should return to the repaired baseline:
- BR1-RTR has two FULL neighbors (1.1.1.1 on Gi0/0 and 3.3.3.3 on Gi0/1).
- HQ networks are back to `[110/2] via 10.255.0.1, Gi0/0`.
- BR1-PC01's trace to 10.10.20.10 is three hops through 10.255.0.1.
- Every router's `show ip route` matches the baseline file.

The backup link stays ready for the next outage.

## What to hand in

- Your symptoms output from step 1, and the one-sentence cause.
- The exact commands you entered, and on which router.
- Your after-repair `show ip ospf neighbor`, `show ip route` and `tracert` from step 3, with the carrier circuit still down.
