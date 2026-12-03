namespace LumiBar;

internal static class WindUnits
{
    private static readonly double[] Thresholds=[.3,1.6,3.4,5.5,8,10.8,13.9,17.2,20.8,24.5,28.5,32.7];
    internal static double? Value(double? kmh,bool metres,bool beaufort)
    {
        if(kmh is not {} value||!double.IsFinite(value)||value<0)return null;
        var ms=value/3.6;
        return beaufort?Thresholds.Count(threshold=>ms>=threshold):metres?ms:value;
    }
    internal static string Label(bool metres,bool beaufort)=>beaufort?"蒲氏":metres?"m/s":"km/h";

    private static readonly string[] Directions=["北风","东北风","东风","东南风","南风","西南风","西风","西北风"];
    internal static string? Direction(double? degrees)
    {
        if(degrees is not {} angle||!double.IsFinite(angle))return null;
        var bearing=((angle%360)+360)%360;
        return Directions[(int)Math.Floor((bearing+22.5)/45)%Directions.Length];
    }
}
