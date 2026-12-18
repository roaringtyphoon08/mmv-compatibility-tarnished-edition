using MapCompat;
try {
    if(args.Length!=1)throw new ArgumentException("Use Launch.cmd or Remove MMV.cmd.");
    Install.Run(args[0]);
    return 0;
} catch(Exception e) {
    Console.Error.WriteLine("MMV: "+e.Message);
    Console.Error.WriteLine("No game was started. Use Remove MMV.cmd to return to standalone Tarnished.");
    return 1;
}
