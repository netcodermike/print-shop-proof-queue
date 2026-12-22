# Print Shop Proof Queue

Order print proof jobs by available time and deadline across a fixed number of proofing stations.

![Excerpt of the sample command output](docs/demo.webp)

## Run

Install the .NET 8 SDK and run these commands from the repository root.

```sh
dotnet build --nologo -c Release
dotnet bin/Release/net8.0/App.dll sample.json
```

## Schedule a queue

Set the number of identical proofing stations and list each job with a
unique ID, a minute when its files are ready, a due minute, and a positive
proofing duration in minutes. Times use one clock measured from shop opening.

Each time a station becomes free, the earliest due job among the available
jobs starts. Ties use ready time and then input order. A proof occupies one
station until it finishes. When the queue is empty the scheduler advances
to the next arrival. The report shows start, finish, waiting time and late
minutes for every job. This dispatch policy produces a reproducible queue
plan.

## Verify

After building, run `python check.py` with Python 3.11 or newer.
The checks cover the sample, edge cases, and invalid inputs.

## Report field `longestWaitMinutes`

Longest time between a job becoming ready and starting proof, in minutes. Zero for no jobs.

Every JSON object must have unique field names, including nested records.
