# E37.2.c

Direct client, dedicated, host, probe, bots and smoke endpoints now require a room key for DTLS. The client begins LiteNetLib after DTLS succeeds and refuses legacy endpoints without downgrade. Key rotation reads the live room key for new sessions. Updated NETPLAY ?2. Local UDP tests passed including 500 bulk messages each way, listen host and 19 initial network checks. Added a rotation test for the final filter. The dedicated CLI smoke passed and Godot client built without warnings. No Mednafen changes.
