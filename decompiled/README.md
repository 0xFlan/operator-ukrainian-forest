# Decompiled release snapshots

This directory contains decompiler output for released Ukrainian Forest
companion DLLs. It is secondary verification evidence. The maintained source
is in `source/runtime`.

The current snapshot is:

```text
[MOD DLL] OperatorUkrainianForest.dll
version: 0.4.15
bytes: 296960
SHA-256: 86F9FC38CC519A68B1AC3B0E506828519D7E064CA9FD0468886C7D183A9A7903
decompiler: ILSpy command-line tool 10.1.1.8388
output: decompiled/release-0.4.15
```

The repository does not include the input DLL in normal Git history. Obtain
the DLL from the matching release asset. A reviewer can hash that DLL and run:

```powershell
ilspycmd --disable-updatecheck --nested-directories -p `
  -o .\decompiled\release-0.4.15 `
  '<MOD_DLL>'
```

Decompiler names and formatting can differ from the authored source. The
snapshot can expose compiler-generated helper types that do not appear as
separate authored files. Use it to verify the compiled release surface. Make
changes in `source/runtime`, not in the generated snapshot.
