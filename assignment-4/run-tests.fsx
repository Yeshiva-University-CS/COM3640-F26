// Builds your project, runs it on every tests/<name>.txt, and compares the output
// with tests/<name>.expected.txt.
//
//   dotnet fsi run-tests.fsx [project-folder] [tests-folder]
//
// Both folders default to the current folder and its "tests" subfolder.

open System
open System.Diagnostics
open System.IO

let args = fsi.CommandLineArgs |> Array.skip 1

let projectDir =
    if args.Length > 0 then args.[0] else "."
    |> Path.GetFullPath

let testsDir =
    if args.Length > 1 then args.[1] else Path.Combine(projectDir, "tests")
    |> Path.GetFullPath

/// Runs a program and returns its exit code, standard output and standard error.
let runProcess (file: string) (arguments: string list) =
    let info = ProcessStartInfo(file)
    arguments |> List.iter info.ArgumentList.Add
    info.RedirectStandardOutput <- true
    info.RedirectStandardError <- true
    info.UseShellExecute <- false
    use proc = Process.Start info
    let stdout = proc.StandardOutput.ReadToEndAsync()
    let stderr = proc.StandardError.ReadToEndAsync()
    proc.WaitForExit()
    proc.ExitCode, stdout.Result, stderr.Result

/// Same text regardless of Windows or Unix line endings and trailing blank lines.
let normalize (text: string) =
    text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n') |> List.ofArray

let firstDifference (expected: string list) (actual: string list) =
    let length = max expected.Length actual.Length
    let at (lines: string list) i = if i < lines.Length then lines.[i] else "<no line>"

    [ 0 .. length - 1 ]
    |> List.tryFind (fun i -> at expected i <> at actual i)
    |> Option.map (fun i -> i + 1, at expected i, at actual i)

type TestResult =
    | Passed
    | Failed of string

let runTest (input: string) =
    let expectedFile = Path.ChangeExtension(input, ".expected.txt")

    if not (File.Exists expectedFile) then
        Failed(sprintf "missing %s" (Path.GetFileName expectedFile))
    else
        let code, stdout, stderr =
            runProcess "dotnet" [ "run"; "--project"; projectDir; "--no-build"; "--"; input ]

        if code <> 0 then
            Failed(sprintf "exit code %d\n%s" code stderr)
        else
            match firstDifference (normalize (File.ReadAllText expectedFile)) (normalize stdout) with
            | None -> Passed
            | Some(line, expected, actual) ->
                Failed(sprintf "output line %d differs\n    expected: %s\n    actual:   %s" line expected actual)

let main () =
    printfn "Building %s ..." projectDir
    let code, stdout, _ = runProcess "dotnet" [ "build"; projectDir; "-nologo"; "-v"; "q" ]

    if code <> 0 then
        printfn "%s" stdout
        printfn "Build failed."
        1
    else
        let inputs =
            Directory.GetFiles(testsDir, "*.txt")
            |> Array.filter (fun f -> not (f.EndsWith ".expected.txt"))
            |> Array.sort
            |> List.ofArray

        let results =
            inputs
            |> List.map (fun input ->
                let result = runTest input
                let name = Path.GetFileName input

                match result with
                | Passed -> printfn "PASS  %s" name
                | Failed why -> printfn "FAIL  %s\n    %s" name why

                result)

        let passed =
            results
            |> List.filter (fun r ->
                match r with
                | Passed -> true
                | Failed _ -> false)
            |> List.length

        printfn "\n%d of %d tests passed." passed results.Length
        if passed = results.Length then 0 else 1

exit (main ())
