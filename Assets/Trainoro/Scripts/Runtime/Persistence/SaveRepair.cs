using System;
using System.Collections;
using System.Reflection;

namespace Trainoro.Persistence
{
    /// <summary>
    /// KI-163: makes parsed save data safe to load: missing lists become empty, empty (null) entries go, and numbers that
    /// aren't finite get the field's start value (often a "not saved" marker the loading code knows). Clamping passes
    /// NaN on, so one bad number would otherwise spread through the club and into the next save.
    /// </summary>
    static class SaveRepair
    {
        public static void Fix(object data)
        {
            if (data == null) return;
            object fresh = null;
            foreach (var f in data.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var t = f.FieldType;
                var value = f.GetValue(data);
                if (t == typeof(float))
                {
                    float x = (float)value;
                    if (!float.IsNaN(x) && !float.IsInfinity(x)) continue;
                    if (fresh == null) fresh = Activator.CreateInstance(data.GetType());
                    f.SetValue(data, f.GetValue(fresh));
                }
                else if (typeof(IList).IsAssignableFrom(t) && !t.IsArray)
                {
                    if (!(value is IList list)) { f.SetValue(data, Activator.CreateInstance(t)); continue; }
                    var element = t.IsGenericType ? t.GetGenericArguments()[0] : typeof(object);
                    if (element.IsPrimitive || element == typeof(string)) continue;
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        var item = list[i];
                        if (item == null) { list.RemoveAt(i); continue; }
                        Fix(item);
                        if (element.IsValueType) list[i] = item; // boxed copy back
                    }
                }
                else if (t.IsClass && t != typeof(string) && !t.IsArray) Fix(value);
            }
        }
    }
}
