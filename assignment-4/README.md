# Assignment 4: Modeling a Clinical Trial in F#

COM-3640 Programming Languages

Write a program that follows one clinical trial from planning through recruiting participants, treating them and analyzing the results. It reads a file of commands, applies them in order, and reports what each one did. You design every type yourself: the goal is a model in which most of the trial's rules cannot be broken at all, and the rest are a short chain of checks that each return a `Result`.

## What this assignment is about

Functional programming and domain modeling. An imperative class has to guard its rules at run time: a field that only means something in some states, a method that must refuse to run in the wrong state, a failure reported by an exception that nothing forces the caller to handle. Functional programming removes those error states instead of guarding them. A discriminated union lets a value carry only the data that is valid for its case, `Option` replaces "not set yet", `Result` makes every failure a value the caller has to deal with, and the compiler checks that every case is handled.

You may use AI tools such as Claude or ChatGPT, Gemini, or official language documentation to help you overcome any issue or blocker you encounter. You <u>may not</u> have a friend write or debug code for you. A friend may point you to a relevant video, webpage, or documentation page. A friend <u>may not</u> share their code, their AI prompts, or their AI conversations with you.

## Setup

Install the .NET SDK, version 9 or later, from [dotnet.microsoft.com](https://dotnet.microsoft.com/download). Use Visual Studio Code or Cursor with the Ionide extension for F#; JetBrains IDEs (including Rider) may not be used for any part of the assignment. Then, in this folder:

```
dotnet new console -lang F# -n ClinicalTrial -o .   # creates ClinicalTrial.fsproj and Program.fs
dotnet run -- tests/sample.txt                      # your program on one command file
dotnet fsi run-tests.fsx                            # builds your project and runs every test in tests/
```

In `ClinicalTrial.fsproj`, add this line to the `<PropertyGroup>`, so that a `match` that misses a case is a build error rather than a warning:

```xml
<WarningsAsErrors>FS0025</WarningsAsErrors>
```

and list your source files in the `<ItemGroup>` in compile order, with `Program.fs` last.

## The program

```
dotnet run -- <commands-file>
```

### The trial's lifecycle

A trial moves through these phases:

```
Planning → Recruiting → Active → Completed
               ↓
           Terminated
```

- **Planning:** the trial exists; its target enrollment (how many participants it needs) may be set and changed.
- **Recruiting:** the target is fixed. People are screened; those whose age is in range are accepted and enrolled, the rest are rejected. Accepted participants may have their Baseline visit recorded.
- **Active:** no more screening. Baseline visits may still be recorded. Each accepted participant with a Baseline visit is randomized into the Treatment or the Control group, and follow-up visits are recorded.
- **Completed:** every accepted participant has had their Final visit. The data is closed and may be analyzed.
- **Terminated:** recruiting failed (see `SCREEN`). Nothing further can happen.

### Input

- The file holds one command per line. A line is split into tokens on spaces and tabs; extra spaces don't matter.
- A blank line, or a line whose first token starts with `#`, is skipped and produces no output.
- Lines are numbered from 1, counting every line in the file, skipped ones included.
- Command words and keywords are case-sensitive: `SCREEN` is a command, `screen` is not.

**Value formats:**

- *participant id:* `P` followed by exactly three digits, e.g. `P007`.
- *date:* `YYYY-MM-DD`, and it must be a real calendar date (`2026-02-30` is not).
- *age:* digits only, 0 to 120.
- *count* (the target): digits only, 2 to 1000.
- *visit type:* one of `Baseline`, `Week4`, `Week8`, `Week12`, `Final`. The last four are the *follow-up* visits, and they happen in that order.
- *severity:* digits only, 0 to 10.
- *systolic* (blood pressure): digits only, 50 to 250.
- *weight:* digits, optionally followed by `.` and more digits (`80`, `165.5`), and greater than 0.
- *symptom-free:* `yes` or `no`.
- *trial id*, *drug* and *indication:* any single token.

### Commands

Each command below lists the phase it is allowed in, the checks it makes **in order**, and its message when it succeeds. The first check that fails rejects the command (see Output). Every command except `TRIAL` is rejected with `no trial has been created` if no trial exists yet.

**`TRIAL <trial-id> <drug> <indication> <min-age> <max-age>`** creates the trial in the Planning phase, with no target. *min-age* must not be greater than *max-age*.
1. A trial already exists → `trial <id> already exists`
- OK: `trial T100 created: Zentrol for Migraine, ages 18-65`

**`TARGET <count>`** sets or changes the target enrollment.
1. Phase is Planning.
- OK: `target enrollment set to 4`

**`RECRUIT`** starts recruiting.
1. Phase is Planning.
2. The target is set → `target enrollment has not been set`
- OK: `recruiting started (target 4)`

**`SCREEN <participant> <date-of-birth> <screening-date>`** screens a person. The date of birth must not be after the screening date.
1. Phase is Recruiting.
2. The participant has not been screened before → `P001 was already screened`
3. Fewer participants than the target have been accepted → `enrollment is full (target 4 reached)`

The participant's age is in full years on the screening date: the screening year minus the birth year, minus one more if the screening date's month and day come before the birth month and day. If the age is within *min-age* to *max-age* (inclusive), the participant is **accepted** and enrolled on the screening date; otherwise they are **rejected**. Both outcomes are OK; both count as screened.

- OK, accepted: `P001 accepted (age 35), enrolled 2026-01-05`
- OK, rejected: `P002 rejected (age 75, outside 18-65)`

After a screening, one note may be added to the end of the message:
- If the number accepted now equals the target: `; target reached (2 of 2)`
- Otherwise, if the number screened is now at least twice the target, the trial moves to **Terminated**: `; trial terminated (4 screened, 1 accepted, target 2)`

**`VISIT <participant> <visit-type> <date> <severity> <systolic> <weight> <symptom-free>`** records a visit that took place on *date*, with its four measurements.

For a **Baseline** visit:
1. Phase is Recruiting or Active.
2. The participant has been screened → `unknown participant P009`
3. The participant was accepted → `P002 was rejected at screening`
4. The participant has no Baseline visit yet → `P001 already has a Baseline visit`
5. The date is on or after the enrollment date → `visit date 2026-01-09 is before enrollment on 2026-01-10`

For a **follow-up** visit:
1. Phase is Active.
2. The participant has been screened → `unknown participant P009`
3. The participant was accepted → `P002 was rejected at screening`
4. The participant has been randomized → `P003 has not been randomized`
5. The participant still has a follow-up visit to go → `P003 has completed all visits`
6. It is the participant's next follow-up visit → `P001's next visit is Week4, not Week8`
7. The date is after the participant's previous visit (Baseline or follow-up) → `visit date 2026-02-07 is not after the previous visit on 2026-02-07`

- OK: `P001 Week4 visit recorded on 2026-02-05`

**`ACTIVATE`** ends recruiting.
1. Phase is Recruiting.
2. The number accepted equals the target → `only 1 of 2 participants accepted`
- OK: `trial is active (2 participants)`

**`RANDOMIZE <participant>`** assigns an accepted participant to a group.
1. Phase is Active.
2. The participant has been screened → `unknown participant P009`
3. The participant was accepted → `P002 was rejected at screening`
4. The participant is not yet in a group → `P001 is already assigned to Control`
5. The participant has a Baseline visit → `P003 has no Baseline visit`

Assignment alternates: the first participant randomized goes to Treatment, the second to Control, the third to Treatment, and so on.
- OK: `P001 assigned to Treatment`

**`COMPLETE`** closes the trial.
1. Phase is Active.
2. Every accepted participant has a Final visit → `P003 has no Final visit` (name the lowest participant id that has none)
- OK: `trial completed (2 participants)`

**`ANALYZE relief`**, **`ANALYZE change <severity|systolic|weight>`**, **`ANALYZE time-to-relief`** compare the two groups.
1. Phase is Completed.

Each analysis computes one result for the Treatment group and one for the Control group:
- **relief:** the percentage of the group whose Final visit was symptom-free.
  OK: `relief at Final visit: Treatment 100.0% (1 of 1), Control 0.0% (0 of 1)`
- **change:** the mean, over the group, of the measurement at Baseline minus the measurement at the Final visit.
  OK: `mean change in systolic, baseline minus final: Treatment 35.50, Control 9.50`
- **time-to-relief:** for each participant, the number of days from their enrollment date to their first symptom-free visit (Baseline included). The result is the median over the participants who had one; for an even count, the median is the mean of the two middle values. A group where nobody had a symptom-free visit shows `no relief`.
  OK: `median days to relief: Treatment 49.0 days (2 of 2), Control 91.0 days (1 of 2)`, or with nobody relieved, `Control no relief (0 of 1)`

Percentages and medians have one decimal place, means two. Format numbers with `sprintf` (e.g. `sprintf "%.1f"`): it always writes a decimal point, while `String.Format` and `ToString` follow the computer's regional settings and may write a comma.

### When a command is not allowed

When the phase is wrong, the rejection names the command and the phase: `SCREEN is not allowed in the Active phase`. For `VISIT`, it names the visit type instead of the command: `Baseline visit is not allowed in the Planning phase`, `Week4 visit is not allowed in the Recruiting phase`.

### Output

Every command line produces exactly one line of output, in one of three forms:

```
line <n>: OK <message>
line <n>: REJECTED <reason>
line <n>: INVALID <problem>
```

- **OK:** the command was applied.
- **REJECTED:** the line is well formed, but a rule doesn't allow it right now (the messages are in Commands, above). Nothing changes.
- **INVALID:** the line itself is malformed, which you can tell without knowing anything about the trial. Nothing changes. Check the number of arguments first, then each argument from left to right, then the two rules that compare arguments (*min-age* ≤ *max-age*, birth date ≤ screening date), and report the first problem:

```
unknown command "<word>"
usage: <the command's syntax, exactly as shown below>
invalid participant id "<token>"
invalid date "<token>"
invalid age "<token>"
invalid age range <min>-<max>
invalid target "<token>"
invalid visit type "<token>"
invalid severity "<token>"
invalid systolic "<token>"
invalid weight "<token>"
invalid symptom-free "<token>"
date of birth <date> is after screening date <date>
```

The `usage:` text for each command (`ANALYZE` with anything other than the three forms above is also a usage error):

```
TRIAL <trial-id> <drug> <indication> <min-age> <max-age>
TARGET <count>
RECRUIT
SCREEN <participant> <date-of-birth> <screening-date>
VISIT <participant> <visit-type> <date> <severity> <systolic> <weight> <symptom-free>
ACTIVATE
RANDOMIZE <participant>
COMPLETE
ANALYZE relief | ANALYZE change <severity|systolic|weight> | ANALYZE time-to-relief
```

**Summary:** after the last line, print a blank line and then:

```
TRIAL <id>: <drug> for <indication>, ages <min>-<max>
state: <phase>
target: <target or "not set">; screened: <n>; accepted: <n>; rejected: <n>
<one line per screened participant, in order of participant id>
commands: <n>; ok: <n>; rejected: <n>; invalid: <n>
```

A participant line is `P002 rejected, age 75` or `P001 accepted 2026-01-05, <group or "not randomized">, visits: <visit types recorded, in order, or "none">`. If no trial was ever created, the first four lines are replaced by the single line `no trial`.

### Sample run

Given a file `sample.txt` containing:

```
# Zentrol migraine trial, target of two participants
TRIAL T100 Zentrol Migraine 18 65
TARGET 2
RECRUIT

SCREEN P001 1990-05-14 2026-01-05
SCREEN P002 1950-03-02 2026-01-05
SCREEN P003 2001-11-30 2026-01-06
VISIT P001 Baseline 2026-01-08 7 142 81.5 no
RANDOMIZE P001
ACTIVATE
VISIT P003 Baseline 2026-01-09 6 128 64.0 no
RANDOMIZE P001
RANDOMIZE P003

VISIT P001 Week4  2026-02-05 5 138 80.9 no
VISIT P003 Week4  2026-02-06 6 127 64.2 no
VISIT P001 Week8  2026-03-05 3 134 80.1 yes
VISIT P003 Week12 2026-03-06 5 126 64.4 no
VISIT P003 Week8  2026-03-06 5 126 64.4 no
VISIT P001 Week12 2026-04-02 2 131 79.6 yes
VISIT P003 Week12 2026-04-03 5 129 64.1 no
VISIT P001 Final  2026-04-30 1 130 79.0 yes
VISIT P003 Final  2026-05-01 4 125 63.8 no
COMPLETE

ANALYZE relief
ANALYZE change severity
ANALYZE time-to-relief
ANALYZE change bmi
```

Output the following when run:

```
$ dotnet run -- sample.txt
line 2: OK trial T100 created: Zentrol for Migraine, ages 18-65
line 3: OK target enrollment set to 2
line 4: OK recruiting started (target 2)
line 6: OK P001 accepted (age 35), enrolled 2026-01-05
line 7: OK P002 rejected (age 75, outside 18-65)
line 8: OK P003 accepted (age 24), enrolled 2026-01-06; target reached (2 of 2)
line 9: OK P001 Baseline visit recorded on 2026-01-08
line 10: REJECTED RANDOMIZE is not allowed in the Recruiting phase
line 11: OK trial is active (2 participants)
line 12: OK P003 Baseline visit recorded on 2026-01-09
line 13: OK P001 assigned to Treatment
line 14: OK P003 assigned to Control
line 16: OK P001 Week4 visit recorded on 2026-02-05
line 17: OK P003 Week4 visit recorded on 2026-02-06
line 18: OK P001 Week8 visit recorded on 2026-03-05
line 19: REJECTED P003's next visit is Week8, not Week12
line 20: OK P003 Week8 visit recorded on 2026-03-06
line 21: OK P001 Week12 visit recorded on 2026-04-02
line 22: OK P003 Week12 visit recorded on 2026-04-03
line 23: OK P001 Final visit recorded on 2026-04-30
line 24: OK P003 Final visit recorded on 2026-05-01
line 25: OK trial completed (2 participants)
line 27: OK relief at Final visit: Treatment 100.0% (1 of 1), Control 0.0% (0 of 1)
line 28: OK mean change in severity, baseline minus final: Treatment 6.00, Control 2.00
line 29: OK median days to relief: Treatment 59.0 days (1 of 1), Control no relief (0 of 1)
line 30: INVALID usage: ANALYZE relief | ANALYZE change <severity|systolic|weight> | ANALYZE time-to-relief

TRIAL T100: Zentrol for Migraine, ages 18-65
state: Completed
target: 2; screened: 3; accepted: 2; rejected: 1
P001 accepted 2026-01-05, Treatment, visits: Baseline Week4 Week8 Week12 Final
P002 rejected, age 75
P003 accepted 2026-01-06, Control, visits: Baseline Week4 Week8 Week12 Final
commands: 26; ok: 23; rejected: 2; invalid: 1
```

(P001 first reported being symptom-free at the Week8 visit, 59 days after enrolling on 2026-01-05.)

**Error handling:** If the commands file cannot be found or read, print the following to standard error and exit with status 1. Do not crash with a raw exception or stack trace.

```
Error: cannot read file "<path>"
```

If the program is not given exactly one argument, print a usage message to standard error and exit with status 1. Otherwise the exit status is 0, however many lines were rejected or invalid.

## Modeling requirements

How you model the domain is up to you, and it is the main thing I grade. Whatever design you choose must meet these requirements:

1. **Parse each line once.** Each line is turned into a value of a command union that you define before any rule is checked. Ids, dates, visit types and measurements are converted from strings at that point, and the rest of the program never sees the raw tokens.
2. **Make illegal states unrepresentable.** Data that only exists in some situations must only be stored in those situations, as the data of a union case, never as a field that is "empty until it's set" or that must be ignored in some states. In particular, your types must make each of these impossible to build:
   - a rejected participant with an enrollment date, a group, or visits
   - a participant in a group who has no Baseline visit
   - a follow-up visit for a participant who has not been randomized
   - a trial past Planning without a target
3. **Failures are values.** Every check that can fail returns a `Result`. Its error side is a union of your own rejection cases, not a string. The message text for each case is written in one place.
4. **The analyses are functions.** Each analysis method is a function, and all of them have the same type. One shared function splits the participants into the Treatment and Control groups and applies whichever method it is given to each group. The `ANALYZE` command only chooses which function to pass.
5. **A pure core.** Only `Program.fs` reads the file and prints. Everything else takes values and returns values.

## Code rules

These apply to every file except `Program.fs`:

- No `mutable`, no `ref` cells, no `for` or `while` loops. Use recursion and the `List`, `Map`, `Option` and `Result` functions (`map`, `filter`, `fold`, `bind`, ...).
- No `null`, `failwith`, `raise`, `invalidArg` or `try ... with`. A missing value is an `Option`; a failure is a `Result`.
- A `match` on a union you defined names every case. It may not end in `_` or a catch-all name standing for the remaining cases, because that silences the compiler when a case is added later. Using `_` for data you don't need inside a case, as in `Accepted (_, progress)`, is fine, and so is a wildcard when matching strings, numbers or lists.

`Program.fs` may catch the exception raised when the file can't be read.

Also:

- Your `.fsproj` contains `<WarningsAsErrors>FS0025</WarningsAsErrors>` (see Setup).
- Your code is in at least three files, in compile order: your types, your logic, and `Program.fs`.
- Only FSharp.Core and the .NET base class library that ship with the SDK: no NuGet packages (no `<PackageReference>` in your `.fsproj`).

## Grading

- 20 points: the public tests in `tests/`.
- 30 points: hidden tests like the public ones, with other trials, dates and measurements.
- 40 points: the modeling requirements, which I grade by reading your code.
- 10 points: the code rules, which I also check by reading your code.

If your project doesn't build, no test can pass.

## The tests

- `tests/` holds command files (`<name>.txt`) and the exact output expected for each (`<name>.expected.txt`): the sample run, every kind of invalid line, commands in the wrong phase, termination, ages on and around birthdays, visit and randomization rules, the analyses, and a file with nothing to do.
- `run-tests.fsx` builds your project, runs it on every command file in `tests/` and shows the first line that differs from the expected output. Run it in this folder with `dotnet fsi run-tests.fsx`, or give it the folders: `dotnet fsi run-tests.fsx <project-folder> <tests-folder>`.
- Your own tests: add pairs of files of your own to `tests/`. I use my own copies of the tests when grading, so they are for you only.

## Submission

Check your work into your Git repo in the PL-COM3640 branch, in an `/assignment-4` folder: your `.fsproj` (exactly one) and all your `.fs` files, so that `dotnet run -- <commands-file>` works in that folder. You are free to check in the rest of the folder you were given too; I grade only your project, and I run it on my own copies of the tests. Do **not** submit `bin/` or `obj/`: keep the `.gitignore` I give you in the folder (it is a hidden file on some systems, so copy it too), and Git will leave them out for you.
