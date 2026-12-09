Use a disposable copy of the Unity project. Copy DoorCorrectionChecks.cs and
InspectAppliances.cs into Assets, outside an Editor folder.

Run Unity 2022.3.62f3 with this command to test the Kitchen Microwave scene.

```text
-batchmode -projectPath <copy> -executeMethod DoorCorrectionChecks.Run -logFile <log path>
```

For the Microwave Fridge Flow scene, use `DoorCorrectionChecks.RunFlow`.
Leave out `-quit` so the checks can finish in Play Mode. Unity exits with
code 0 on success or 1 on failure. The checks change the scene in memory
and write screenshots to the project copy.

The Blender scene checks also use InspectAppliances.cs for screenshots.
results.txt records the original run.
