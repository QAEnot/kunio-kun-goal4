# E8.h notes

- The listing has 60 "C D" instructions right after a data table (131 bytes, e.g. 05:807A RTS, 05:BB47 LDA). A rule keeping
  all of them would add 106 code bytes that the inventory lacks, with no confirmed read: not done. Each new confirmed case
  (a sparse-ROM stop) goes into `READ_PAST` with its evidence.
- The dynamic logs (`artifacts/rom-reads.*.json`) are not present locally, so the generator was not rerun end to end;
  checked instead: `load_tables` old vs new differ only in 0x14DBB.
