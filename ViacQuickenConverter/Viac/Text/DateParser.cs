using System;
using System.Globalization;

namespace ViacQuickenConverter.Viac.Text
{
    public static class DateParser
    {
        // VIAC prints dates as day.month.year, for example 05.03.2025.
        // The format is fixed here, so that the result does not depend on the regional settings of the machine.
        private const string ViacDateFormat = "d.M.yyyy";

        public static bool TryParse(string value, out DateTime date)
        {
            return DateTime.TryParseExact(value, ViacDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }
    }
}
