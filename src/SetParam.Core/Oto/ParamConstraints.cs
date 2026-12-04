namespace SetParam.Core.Oto;

/// <summary>可拖动的参数种类。</summary>
public enum ParamKind
{
    S,
    O,
    P,
    C,
    E,
}

/// <summary>
/// 一行的参数（秒，绝对位置）。E 是绝对时间；<see cref="EIsRelativeToS"/> 只表示 oto 里的 E&lt;0
/// （相对 S 的写法），默认约束下移动 S 时绝对右边界保持不动，写回时再按 E = S - Eabs 重算数值。
/// </summary>
public readonly record struct ParamValues(
    double S,
    double O,
    double P,
    double C,
    double E,
    bool EIsRelativeToS = false);

/// <summary>参数挤压规则（对应旧版 <c>v(setS)</c>、<c>v(setP)</c>、<c>v(blankBroom)</c>、<c>v(minusO)</c>）。</summary>
public sealed class ParamConstraintOptions
{
    /// <summary>拖动 S 时是否同时移动同 wav 其它行（对应旧版 Alt-F1；单行约束里通常 false）。</summary>
    public bool ChangeOtherRows { get; init; }

    /// <summary>旧版 <c>v(setS)</c>：true = 改 S 数值时不动其它参数值（位置一起平移）。</summary>
    public bool MoveSMovesOthers { get; init; }

    /// <summary>旧版 <c>v(setP)</c>：true = 改 P 时保留相对关系（等价于一起平移）。</summary>
    public bool MovePMovesOthers { get; init; }

    /// <summary>
    /// 联动平移：拖动任意一根参数线，S/O/P/C/E 全部跟着平移（保持相对关系）。
    /// 对应用户要求的“自选一根线拖动，其他线跟着平移”和 setP=0 的效果。
    /// </summary>
    public bool LinkAllParams { get; init; }

    /// <summary>旧版 <c>v(blankBroom)</c>：true = 挤压其它参数；false = 被其它参数挡住。</summary>
    public bool PushOthers { get; init; } = true;

    /// <summary>旧版 <c>v(minusO)</c>：O 是否允许为负（在 S 左边）。</summary>
    public bool AllowNegativeO { get; init; }

    public double SoundLength { get; init; }

    /// <summary>整数毫秒模式：松手后把数值四舍五入到 1 ms。</summary>
    public bool IntegerMilliseconds { get; init; }
}

/// <summary>
/// 旧版 <c>setParam</c>（<c>source_proc-setParam.tcl:8386</c>）的参数约束部分。
/// 只做纯函数：输入当前值和目标值，输出约束后的值，不依赖 UI / 波形对象。
///
/// 已实现：S / E / O / P / C 的常规挤压（blankBroom 推或挡），以及 setS=0 的“整体平移”模式。
/// 未实现：setP=0 的 P 特殊模式（旧版逻辑依赖 paramU 的相对值，等接表格时再补）。
/// </summary>
public static class ParamConstraints
{
    public static ParamValues Apply(
        ParamValues values,
        ParamKind kind,
        double newSeconds,
        ParamConstraintOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var length = Math.Max(options.SoundLength, 0);
        newSeconds = Math.Clamp(newSeconds, 0, length);

        if (options.LinkAllParams)
        {
            return LinkAll(values, kind, newSeconds, options, length);
        }

        var result = kind switch
        {
            // 旧版默认 setS=1：S 移动时 C/P/O（相对 S 的偏移）跟着走，正 E（距末尾）保持不动。
            // 这正是“其它线跟随 S”，而不是把整块（含 E）刚性平移。
            ParamKind.S => MoveWholeS(values, newSeconds, length, options),
            ParamKind.E => MoveE(values, newSeconds, options, length),
            ParamKind.O => MoveO(values, newSeconds, options, length),
            ParamKind.P => MoveP(values, newSeconds, length),
            ParamKind.C => MoveC(values, newSeconds, length),
            _ => values,
        };

        if (options.IntegerMilliseconds)
        {
            result = new ParamValues(
                RoundMs(result.S),
                RoundMs(result.O),
                RoundMs(result.P),
                RoundMs(result.C),
                RoundMs(result.E),
                result.EIsRelativeToS);
        }

        return result;
    }

    /// <summary>四舍五入到 1 ms（用于整数毫秒模式）。</summary>
    public static double RoundMilliseconds(double seconds)
        => Math.Round(seconds * 1000d, MidpointRounding.AwayFromZero) / 1000d;

    private static ParamValues LinkAll(
        ParamValues v,
        ParamKind kind,
        double newSeconds,
        ParamConstraintOptions options,
        double length)
    {
        var current = kind switch
        {
            ParamKind.S => v.S,
            ParamKind.O => v.O,
            ParamKind.P => v.P,
            ParamKind.C => v.C,
            ParamKind.E => v.E,
            _ => v.S,
        };

        var delta = newSeconds - current;
        var lowest = Math.Min(Math.Min(v.S, v.O), Math.Min(v.P, Math.Min(v.C, v.E)));
        var highest = Math.Max(Math.Max(v.S, v.O), Math.Max(v.P, Math.Max(v.C, v.E)));
        var floor = options.AllowNegativeO ? -length : 0;

        delta = Math.Clamp(delta, floor - lowest, length - highest);
        if (options.IntegerMilliseconds)
        {
            // 整体平移用整数毫秒的增量，保持各线之间的相对间隔不变。
            delta = RoundMs(delta);
        }

        var result = new ParamValues(
            Math.Clamp(v.S + delta, floor, length),
            Math.Clamp(v.O + delta, floor, length),
            Math.Clamp(v.P + delta, floor, length),
            Math.Clamp(v.C + delta, floor, length),
            Math.Clamp(v.E + delta, floor, length),
            v.EIsRelativeToS);

        return result;
    }

    private static ParamValues MoveWholeS(
        ParamValues v,
        double newS,
        double length,
        ParamConstraintOptions options)
    {
        var oldS = v.S;

        // setS=0（MoveSMovesOthers=true）：其它数值不变，整块跟着 S 平移。
        // 这里 E 也一起平移；负 E 的原始数值（S-E 的偏移）保持不变，绝对右边界随块移动。
        if (options.MoveSMovesOthers)
        {
            var lowest = Math.Min(Math.Min(v.S, v.P), Math.Min(v.C, v.E));
            var highest = Math.Max(Math.Max(v.S, v.O), Math.Max(v.P, Math.Max(v.C, v.E)));
            var floor = options.AllowNegativeO ? -length : 0;
            var minDelta = Math.Max(-lowest, floor - v.O);
            var maxDelta = length - highest;
            var delta = Math.Clamp(newS, 0, length) - oldS;
            delta = Math.Clamp(delta, Math.Min(minDelta, maxDelta), Math.Max(minDelta, maxDelta));

            return v with
            {
                S = Math.Clamp(v.S + delta, 0, length),
                C = Math.Clamp(v.C + delta, 0, length),
                P = Math.Clamp(v.P + delta, 0, length),
                O = Math.Clamp(v.O + delta, floor, length),
                E = Math.Clamp(v.E + delta, 0, length),
            };
        }

        // setS=1（默认）：其它参数在 wav 里的绝对位置不变，只重算数值。
        // E 始终是绝对时间：正 E（距末尾）和负 E（相对 S 记法）都不能被 S 平移；
        // 负 E 写回 oto 时由 WriteValues 按 E = S - Eabs 重算，所以数值会随 S 改变。
        var target = Math.Clamp(newS, 0, length);
        var e = Math.Clamp(v.E, 0, length);
        var o = v.O;
        var p = v.P;
        var c = v.C;
        var constrainO = !options.AllowNegativeO;

        if (options.PushOthers)
        {
            // blankBroom=true：S 向右越过谁，就把谁推到 S（只推原本在 S 右边、被越过的）。
            if (constrainO && o >= oldS && target > o) o = target;
            if (p >= oldS && target > p) p = target;
            if (c >= oldS && target > c) c = target;
            if (e >= oldS && target > e) e = target;
        }
        else
        {
            // blankBroom=false：被右侧最近的参数挡住。
            var limit = target;
            if (constrainO && o >= oldS) limit = Math.Min(limit, o);
            if (p >= oldS) limit = Math.Min(limit, p);
            if (c >= oldS) limit = Math.Min(limit, c);
            if (e >= oldS) limit = Math.Min(limit, e);
            target = Math.Clamp(limit, 0, length);
        }

        return v with { S = target, O = o, P = p, C = c, E = e };
    }

    private static ParamValues MoveE(ParamValues v, double newE, ParamConstraintOptions options, double length)
    {
        var e = Math.Min(newE, length);

        if (options.PushOthers)
        {
            if (v.S > e) v = v with { S = e };
            if (v.C > e) v = v with { C = e };
            if (v.P > e) v = v with { P = e };
            if (v.O > e) v = v with { O = e };
        }
        else
        {
            e = Math.Max(e, v.S);
            e = Math.Max(e, v.C);
            e = Math.Max(e, v.P);
            e = Math.Max(e, v.O);
        }

        return v with { E = Math.Clamp(e, 0, length) };
    }

    private static ParamValues MoveO(ParamValues v, double newO, ParamConstraintOptions options, double length)
    {
        var o = Math.Clamp(newO, options.AllowNegativeO ? -length : 0, length);

        // 与旧版相同的 elseif 顺序：先看 S，再看 C，再看 E。
        if (!options.AllowNegativeO && o < v.S)
        {
            o = v.S;
        }
        else if (o > v.C)
        {
            o = v.C;
        }
        else if (o > v.E)
        {
            o = v.E;
        }
        else if (o > length)
        {
            o = length;
        }

        return v with { O = Math.Clamp(o, options.AllowNegativeO ? -length : 0, length) };
    }

    private static ParamValues MoveP(ParamValues v, double newP, double length)
    {
        var p = Math.Clamp(newP, 0, length);

        if (p < v.S)
        {
            p = v.S;
        }
        else if (p > v.C)
        {
            p = v.C;
        }
        else if (p > v.E)
        {
            p = v.E;
        }
        else if (p > length)
        {
            p = length;
        }

        return v with { P = Math.Clamp(p, 0, length) };
    }

    private static ParamValues MoveC(ParamValues v, double newC, double length)
    {
        var c = Math.Clamp(newC, 0, length);

        // C 不能小于 S/P/O。
        c = Math.Max(c, v.S);
        c = Math.Max(c, v.P);
        c = Math.Max(c, v.O);

        if (c > v.E)
        {
            c = v.E;
        }
        else if (c > length)
        {
            c = length;
        }

        return v with { C = Math.Clamp(c, 0, length) };
    }

    private static double RoundMs(double seconds)
        => Math.Round(seconds * 1000d, MidpointRounding.AwayFromZero) / 1000d;
}
