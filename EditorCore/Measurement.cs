using System;
using System.Collections.Generic;
using System.Linq;

namespace Kvant.Editor
{
    // A snapshot of one row. The adapter supplies the physical fields and their values.
    public sealed class Measurement
    {
        private readonly Dictionary<string, object> fields;

        public Measurement(int id, IEnumerable<KeyValuePair<string, object>> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            Id = id;
            var collection = values as ICollection<KeyValuePair<string, object>>;
            fields = new Dictionary<string, object>(collection == null ? 0 : collection.Count, StringComparer.Ordinal);
            foreach (var pair in values)
            {
                if (pair.Key == "ID") throw new ArgumentException("Supply ID separately.");
                ValidateValue(pair.Key, pair.Value);
                fields.Add(pair.Key, pair.Value);
            }
        }

        // Only internal, already validated immutable snapshots can share storage.
        private Measurement(Dictionary<string, object> snapshot, int id)
        {
            fields = snapshot;
            Id = id;
        }

        internal Measurement WithId(int id) { return new Measurement(fields, id); }

        public int Id { get; private set; }
        public DateTime? Timestamp { get { return (DateTime?)Get("DT"); } }
        public string Name { get { return (string)Get("Name"); } }
        public string Element { get { return (string)Get("Element"); } }

        public object Get(string field)
        {
            object value;
            return fields.TryGetValue(field, out value) ? value : null;
        }

        internal IEnumerable<KeyValuePair<string, object>> FieldValues
        {
            get { foreach (var pair in fields) yield return pair; }
        }

        // A missing optional field and an explicit null can compare equal for display,
        // but the stored schema must match before two immutable rows share storage.
        internal bool HasIdenticalFields(Measurement other)
        {
            if (Id != other.Id || fields.Count != other.fields.Count) return false;
            foreach (var pair in fields)
            {
                object value;
                if (!other.fields.TryGetValue(pair.Key, out value) || !SameValue(pair.Value, value)) return false;
            }
            return true;
        }

        public IDictionary<string, object> CopyFields()
        {
            return new Dictionary<string, object>(fields, StringComparer.Ordinal);
        }

        public Measurement WithValue(string field, object value)
        {
            if (!fields.ContainsKey(field) && !Optional.Contains(field))
                throw new ArgumentException("Field is not present in the row.", "field");
            ValidateValue(field, value);
            if (SameValue(Get(field), value)) return this;

            var updated = new Dictionary<string, object>(fields, StringComparer.Ordinal);
            if (value == null && Optional.Contains(field)) updated.Remove(field);
            else updated[field] = value;
            return new Measurement(updated, Id);
        }

        private static readonly HashSet<string> Optional = new HashSet<string> {
            "Method", "Procedure", "Calibration", "ReplicateNumbers", "Replicates", "RSKO", "Amount", "Volume",
            "Dilution", "AmountUnit", "IsBlank", "BlankName", "BlankConc", "ManualResult",
            "SampleStored", "StoredConc", "StoredUnit"
        };

        internal bool HasSameValues(Measurement other)
        {
            return ReferenceEquals(this, other) ||
                (other != null && Id == other.Id &&
                 fields.All(pair => SameValue(pair.Value, other.Get(pair.Key))) &&
                 other.fields.All(pair => pair.Value == null || fields.ContainsKey(pair.Key)));
        }

        private static bool SameValue(object left, object right)
        {
            if (left is double && right is double)
                return BitConverter.DoubleToInt64Bits((double)left) ==
                    BitConverter.DoubleToInt64Bits((double)right);
            if (left is DateTime && right is DateTime)
                return ((DateTime)left).ToBinary() == ((DateTime)right).ToBinary();
            return object.Equals(left, right);
        }

        private static void ValidateValue(string field, object value)
        {
            if (String.IsNullOrEmpty(field)) throw new ArgumentException("Field name is required.");
            if (value == null) return;

            if ((field == "DT" && !(value is DateTime)) ||
                ((field == "Name" || field == "Element") && !(value is string)))
                throw new ArgumentException("Invalid value type for " + field + ".");

            if (!(value is string || value is DateTime || value is double ||
                  value is int || value is short || value is bool || value is byte))
                throw new ArgumentException("Unsupported value type for " + field + ".");
        }
    }
}
