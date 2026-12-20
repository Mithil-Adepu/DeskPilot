# Performance evidence
Recomputed the two main v0.9.0 process distributions from resources.csv. Original UI n=1454 median 144.42 MiB p95 153.88 peak 157.42. Restart n=1078 median 140.25 MiB p95 160.65 peak 173.88. QA reports peak sampled CPU 47.8%, zero unresponsive samples, one warm 1708 ms startup, Edge review median 1439 ms. These include observation costs. No candidate Windows samples yet.

Same-host fake alternating sequence in archived Sim.cs took 12095 ms for 40 actions on tag and 1205 ms for four actions on RC. This measures an earlier stop, not faster model or desktop execution. Simulated polling verified scheduled delays, not wall-clock UIA latency.

Record at least 30 comparable operations per mode with Show local timings and the same laptop, power mode, app versions, viewport, scaling and active windows. Record first run separately. Summarize p50 and p95 per stage and working set, CPU delta divided by elapsed time and logical processors, and idle trend. Report capture and encode together and separate them from planning and user review. Watch repeated document and ancestor queries on long pages. No performance win claimed.
