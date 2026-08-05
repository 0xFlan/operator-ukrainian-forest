# Decompiled release snapshots

This directory contains decompiler output for released Ukrainian Forest
companion DLLs. It is secondary verification evidence. The maintained source
is in `source/runtime`.

The current snapshot is:

```text
[MOD DLL] OperatorUkrainianForest.dll
version: 0.4.17
bytes: 298496
SHA-256: 16145AC7EF251A40CA6DFEFB13AC2DD5C2E2724FB8D156BE090EE96A3C7C4130
decompiler: ILSpy command-line tool 10.1.1.8388
output: decompiled/release-0.4.17
```

The repository does not include the input DLL in normal Git history. Obtain
the DLL from the matching release asset. A reviewer can hash that DLL and run:

```powershell
ilspycmd --disable-updatecheck --nested-directories -p `
  -o .\decompiled\release-0.4.17 `
  '<MOD_DLL>'
```

Decompiler names and formatting can differ from the authored source. The
snapshot can expose compiler-generated helper types that do not appear as
separate authored files. Use it to verify the compiled release surface. Make
changes in `source/runtime`, not in the generated snapshot.
