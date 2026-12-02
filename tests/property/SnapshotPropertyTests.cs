// T-S1-06 : propriété des snapshots : toute suite de champs écrite puis relue redonne les mêmes valeurs.
using System.IO;
using Core.Math;
using Core.Sim;
using NUnit.Framework;

namespace Tests.Property
{
    [TestFixture]
    public class SnapshotPropertyTests
    {
        [FsCheck.NUnit.Property(MaxTest = 500)]
        public bool WriteRead_SuiteQuelconque_AllerRetour(long[] longs, int[] ints, string[] texts, bool flag, ulong rng)
        {
            longs = longs ?? new long[0];
            ints = ints ?? new int[0];
            texts = texts ?? new string[0];
            var stream = new MemoryStream();
            var w = new SnapshotWriter(stream, 1);
            w.WriteCount(longs.Length);
            foreach (long v in longs)
            {
                w.WriteFix(Fix.FromRaw(v));
            }
            w.WriteCount(ints.Length);
            foreach (int v in ints)
            {
                w.WriteInt32(v);
            }
            w.WriteCount(texts.Length);
            foreach (string t in texts)
            {
                w.WriteString(t ?? "");
            }
            w.WriteBool(flag);
            w.WritePcg32(new Pcg32State(rng, rng | 1));
            w.Complete();

            stream.Position = 0;
            var r = new SnapshotReader(stream);
            if (r.ReadCount(8) != longs.Length)
            {
                return false;
            }
            foreach (long v in longs)
            {
                if (r.ReadFix().Raw != v)
                {
                    return false;
                }
            }
            if (r.ReadCount(4) != ints.Length)
            {
                return false;
            }
            foreach (int v in ints)
            {
                if (r.ReadInt32() != v)
                {
                    return false;
                }
            }
            if (r.ReadCount(4) != texts.Length)
            {
                return false;
            }
            foreach (string t in texts)
            {
                if (r.ReadString() != (t ?? ""))
                {
                    return false;
                }
            }
            bool ok = r.ReadBool() == flag && r.ReadPcg32() == new Pcg32State(rng, rng | 1);
            r.ReadEnd();
            return ok;
        }
    }
}
