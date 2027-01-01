using System;

namespace Sanctuary.Home
{
    public sealed class ShelterBoard
    {
        public const int Width = 4, Size = Width * Width, MaxLevel = 15;
        public const int Starter = (Width/2)*Width + Width/2;
        public const int LegacySize = 25;
        public static int[] Migrate(int[] old,System.Collections.Generic.List<int> pending)
        {
            if(old.Length!=LegacySize)throw new ArgumentException("Expected a 5x5 layout");
            var levels=new int[Size];
            for(int row=0;row<Width;row++)Array.Copy(old,row*5,levels,row*Width,Width);
            int overflow=0;
            for(int i=0;i<old.Length;i++)
            {
                if(old[i]==0 || (i/5<Width && i%5<Width))continue;
                int empty=Array.IndexOf(levels,0);
                if(empty>=0)levels[empty]=old[i];
                else pending.Insert(overflow++,old[i]);
            }
            return levels;
        }
        public readonly int[] Levels;
        public int Selected { get; private set; } = -1;
        public bool Moving { get; private set; }
        public int Level => Selected < 0 ? 0 : Levels[Selected];
        public enum Drop { None, Move, Swap, Merge, MaxLevel }

        public ShelterBoard(int[] levels)
        {
            if (levels == null || levels.Length != Size ||
                Array.Exists(levels, v => v < 0 || v > MaxLevel))
                throw new ArgumentException("Invalid shelter layout");
            Levels = (int[])levels.Clone();
        }

        public void Select(int index)
        {
            Moving = false;
            Selected = index>=0 && index<Size && Levels[index]!=0 ? index : -1;
        }

        public void StartMove() => Moving = Selected >= 0;

        public Drop ActionAt(int target)
        {
            if (!Moving || target<0 || target>=Size || target==Selected) return Drop.None;
            if (Levels[target]==0) return Drop.Move;
            if (Levels[target]!=Level) return Drop.Swap;
            return Level<MaxLevel ? Drop.Merge : Drop.MaxLevel;
        }

        public bool Empty => !Array.Exists(Levels,level=>level>0);

        public bool Remove(int index,int expectedLevel)
        {
            if (Moving || index<0 || index>=Size || expectedLevel<=0 || Levels[index]!=expectedLevel)
                return false;
            Levels[index]=0;
            Select(-1);
            return true;
        }

        public bool RestoreStarter()
        {
            if (Moving || !Empty) return false;
            Levels[Starter]=1;
            return true;
        }

        public bool Place(int target)
        {
            var action=ActionAt(target);
            if (action==Drop.None || action==Drop.MaxLevel) return false;
            int source=Level;
            Levels[Selected]=action==Drop.Swap ? Levels[target] : 0;
            Levels[target]=action==Drop.Merge ? source+1 : source;
            Select(target);
            return true;
        }
    }
}
