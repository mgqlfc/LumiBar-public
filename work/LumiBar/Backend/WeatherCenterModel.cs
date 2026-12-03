using System.Globalization;

namespace LumiBar;

internal enum LifeIndexLevel
{
    Optimal,
    Positive,
    Moderate,
    Caution,
    Alert,
    Cool
}

internal readonly record struct AxisRange(double Min,double Max);

internal readonly record struct MoonPhaseInfo(double Illumination,bool Waxing,bool IsKnown);

internal readonly record struct NumericToken(string Prefix,double Value,int Decimals,string Suffix)
{
    internal string Format(double current)
    {
        if(!double.IsFinite(current))return $"{Prefix}—{Suffix}";
        var rounded=Math.Round(current,Decimals,MidpointRounding.AwayFromZero);
        if(rounded==0)rounded=0; // avoid "-0"
        var pattern=Decimals<=0?"0":"0."+new string('0',Decimals);
        return Prefix+rounded.ToString(pattern,CultureInfo.InvariantCulture)+Suffix;
    }
}

internal static class WeatherCenterModel
{
    /// <summary>
    /// Computes thermodynamic dew point (°C) via the Magnus-Tetens formula when a provider
    /// supplies observed air temperature and relative humidity but omits current dew point.
    /// </summary>
    internal static double? EstimateDewPointC(double temperatureC,double humidityPercent)
    {
        if(!double.IsFinite(temperatureC)||!double.IsFinite(humidityPercent)||
           temperatureC is < -100 or > 100||humidityPercent is <= 0 or > 100)
            return null;
        const double a=17.625,b=243.04;
        var gamma=Math.Log(humidityPercent/100d)+a*temperatureC/(b+temperatureC);
        var denominator=a-gamma;
        if(Math.Abs(denominator)<1e-6)return null;
        var dew=b*gamma/denominator;
        return double.IsFinite(dew)?dew:null;
    }

    /// <summary>
    /// Computes clean Y-axis bounds that never dip below zero for non-negative quantities,
    /// optionally anchor the bottom at 0, and clamp flat-range padding against a hard ceiling.
    /// </summary>
    internal static AxisRange ComputeAxisRange(
        IEnumerable<double> values,
        bool allowNegative=true,
        bool anchorZero=false,
        double? hardMax=null,
        double defaultZeroMax=10)
    {
        var hasValue=false;
        var min=double.PositiveInfinity;
        var max=double.NegativeInfinity;
        foreach(var raw in values)
        {
            if(!double.IsFinite(raw))continue;
            var value=allowNegative?raw:Math.Max(0,raw);
            if(value<min)min=value;
            if(value>max)max=value;
            hasValue=true;
        }
        if(!hasValue)return new(0,Math.Max(1,defaultZeroMax));

        if(!allowNegative&&anchorZero)min=0;

        if(Math.Abs(max-min)<1e-9)
        {
            if(!allowNegative&&max<=0)
            {
                var top=defaultZeroMax>0?defaultZeroMax:1;
                if(hardMax is {} cap&&cap>0)top=Math.Min(top,cap);
                return new(0,top);
            }
            var mag=Math.Abs(max);
            var pad=mag>1e12?mag*1e-6:Math.Max(1,mag*0.08);
            var low=allowNegative?min-pad:Math.Max(0,anchorZero?0:min-pad);
            var high=max+pad;
            if(!double.IsFinite(high))high=max;
            if(!double.IsFinite(low))low=min;
            if(hardMax is {} maxCap&&high>maxCap&&max<=maxCap)
            {
                high=maxCap;
                if(high-low<1e-6)low=allowNegative?high-pad*2:Math.Max(0,high-pad*2);
            }
            if(high<=low)high=low+1;
            return new(low,high);
        }

        if(!allowNegative&&min<0)min=0;
        return new(min,max);
    }

    /// <summary>
    /// Formats a Y-axis tick label with span-adaptive precision so narrow ranges
    /// (e.g. 0..0.04 mm trace rain or 1013.1..1013.4 hPa pressure) never collapse into duplicate labels.
    /// </summary>
    internal static string FormatAxisTick(double value,double span)
    {
        if(!double.IsFinite(value))return "";
        var absSpan=double.IsFinite(span)?Math.Abs(span):0;
        if(absSpan is > 0 and < 0.25&&Math.Abs(value)<100)
        {
            var r2=Math.Round(value,2,MidpointRounding.AwayFromZero);
            if(r2==0)r2=0;
            return r2.ToString("0.##",CultureInfo.InvariantCulture);
        }
        if(absSpan is > 0 and < 2.5)
        {
            var r1=Math.Round(value,1,MidpointRounding.AwayFromZero);
            if(r1==0)r1=0;
            return r1.ToString("0.#",CultureInfo.InvariantCulture);
        }
        if(Math.Abs(value)<0.05)value=0;
        return Math.Abs(value)>=100
            ?Math.Round(value,0,MidpointRounding.AwayFromZero).ToString("0",CultureInfo.InvariantCulture)
            :Math.Round(value,1,MidpointRounding.AwayFromZero).ToString("0.#",CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Classifies Chinese/English life index categories into semantic severity levels
    /// so cards highlight good vs. cautionary conditions with clear color coding.
    /// </summary>
    internal static LifeIndexLevel ClassifyLifeIndex(string? category,string? type=null)
    {
        var text=(category??"").Trim();
        if(text.Length==0)return LifeIndexLevel.Moderate;

        // Cold / moisturizing / heating advisory (cool sky-blue accent)
        if(text.Contains("寒冷")||text=="冷"||text.Contains("较冷")||text.Contains("制暖")||
           text is "保湿" or "滋润保湿" or "防脱水")
            return LifeIndexLevel.Cool;

        // Explicit positive/optimal categories (order matters: "极不易发" before "极易发", "较少开启" before "开启")
        if(text.Contains("极不易发")||text.Contains("不易发")||text=="少发"||text=="不需要"||
           text=="极适宜"||text=="适宜"||text=="舒适"||text=="极舒适"||text=="非常舒适"||text=="优"||text=="良好"||
           text=="最弱"||text=="弱")
            return LifeIndexLevel.Optimal;

        if(text.Contains("极不宜")||text.Contains("极不舒适")||text.Contains("很不舒适")||
           text.Contains("非常不舒适")||text=="不舒适"||text=="不宜"||text=="不适宜"||
           text=="很差"||text=="极易发"||text=="很强"||text=="极强"||text=="炎热"||
           text.Contains("非常必要")||text.Contains("很必要"))
            return LifeIndexLevel.Alert;

        if(text.Contains("较不宜")||text.Contains("不太适宜")||text.Contains("较不舒适")||
           text=="较差"||text=="易发"||text=="强"||text=="必要"||text=="热"||
           text.Contains("长时间开启"))
            return LifeIndexLevel.Caution;

        if(text.Contains("较适宜")||text.Contains("基本适宜")||text.Contains("较舒适")||
           text.Contains("较少开启")||text=="良"||text=="较好"||text=="较弱")
            return LifeIndexLevel.Positive;

        if(text=="一般"||text=="中"||text=="中等"||text.Contains("较易发")||text=="需要"||
           text=="去油"||text.Contains("防晒")||text.Contains("开启"))
            return LifeIndexLevel.Moderate;

        return type switch
        {
            "3" => LifeIndexLevel.Cool,
            _ => LifeIndexLevel.Moderate
        };
    }

    /// <summary>
    /// Maps Chinese or English moon phase labels to illumination fraction [0..1] and waxing state.
    /// </summary>
    internal static MoonPhaseInfo ResolveMoonPhase(string? label)
    {
        var text=(label??"").Trim();
        if(text.Length==0)return new(0.5,true,false);
        if(text.Contains("新月")||text.Contains("朔")||text.Contains("New",StringComparison.OrdinalIgnoreCase))
            return new(0.0,true,true);
        if(text.Contains("娥眉")||text.Contains("蛾眉")||text.Contains("眉月")||text.Contains("Waxing Crescent",StringComparison.OrdinalIgnoreCase))
            return new(0.22,true,true);
        if(text.Contains("上弦")||text.Contains("First Quarter",StringComparison.OrdinalIgnoreCase))
            return new(0.5,true,true);
        if(text.Contains("盈凸")||text.Contains("Waxing Gibbous",StringComparison.OrdinalIgnoreCase))
            return new(0.78,true,true);
        if(text.Contains("满月")||text.Contains("望")||text.Contains("Full",StringComparison.OrdinalIgnoreCase))
            return new(1.0,true,true);
        if(text.Contains("亏凸")||text.Contains("Waning Gibbous",StringComparison.OrdinalIgnoreCase))
            return new(0.78,false,true);
        if(text.Contains("下弦")||text.Contains("Last Quarter",StringComparison.OrdinalIgnoreCase)||text.Contains("Third Quarter",StringComparison.OrdinalIgnoreCase))
            return new(0.5,false,true);
        if(text.Contains("残月")||text.Contains("Waning Crescent",StringComparison.OrdinalIgnoreCase))
            return new(0.22,false,true);
        return new(0.5,true,false);
    }

    /// <summary>
    /// Parses a single leading/embedded numeric reading (e.g. "18.5°C", "82 CN AQI", "1022.8 hPa")
    /// for smooth tabular numeric tweening. Returns null for non-numeric readings like "—" or "西北风".
    /// </summary>
    internal static NumericToken? TryParseNumeric(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return null;
        var start=-1;
        for(var i=0;i<text.Length;i++)
        {
            var ch=text[i];
            if(char.IsAsciiDigit(ch)||((ch=='-'||ch=='+')&&i+1<text.Length&&char.IsAsciiDigit(text[i+1])))
            {
                start=i;
                break;
            }
        }
        if(start<0)return null;
        var end=start+1;
        var hasDot=false;
        var decimals=0;
        while(end<text.Length)
        {
            var ch=text[end];
            if(char.IsAsciiDigit(ch))
            {
                if(hasDot)decimals++;
                end++;
            }
            else if(ch=='.'&&!hasDot&&end+1<text.Length&&char.IsAsciiDigit(text[end+1]))
            {
                hasDot=true;
                end++;
            }
            else break;
        }
        var slice=text[start..end];
        if(!double.TryParse(slice,NumberStyles.Float,CultureInfo.InvariantCulture,out var value)||!double.IsFinite(value))
            return null;
        return new(text[..start],value,decimals,text[end..]);
    }
}
