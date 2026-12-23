namespace CosmicKitchen
{
    public enum FeatureUnlock { None, Fries, Menu, Crew, Drinks, Equipment, Friends }
    public enum TutorialAction { None, Swipe, Pack, Slice, Wait, Take, Serve, Collect, Drink }

    // The existing save counter is the only checkpoint. Starting or abandoning a shift never writes it.
    public readonly struct TutorialProgress
    {
        public readonly int Shift;
        readonly bool unrestricted;
        public TutorialProgress(int completed, bool unrestricted = false)
        {
            Shift = completed + 1;
            this.unrestricted = unrestricted;
        }

        public int GuestLimit => unrestricted ? 0 : Shift == 1 ? 1 : Shift == 2 ? 3 : 0;
        public bool Guided => GuestLimit > 0;
        public bool Fries => unrestricted || Shift >= 2;
        public bool Drinks => unrestricted || Shift >= 7;
        public bool Menu => unrestricted || Shift > 2;
        public bool Friends => unrestricted || Shift >= 4;
        public bool Crew => unrestricted || Shift >= 5;
        public bool Equipment => unrestricted || Shift > 10;
        public bool PromptOpen => Guided && Shift == 2;

        public FeatureUnlock NewFeature
        {
            get
            {
                if (unrestricted || Shift <= 1) return FeatureUnlock.None;
                var previous = new TutorialProgress(Shift - 2);
                if (Fries && !previous.Fries) return FeatureUnlock.Fries;
                if (Menu && !previous.Menu) return FeatureUnlock.Menu;
                if (Friends && !previous.Friends) return FeatureUnlock.Friends;
                if (Crew && !previous.Crew) return FeatureUnlock.Crew;
                if (Drinks && !previous.Drinks) return FeatureUnlock.Drinks;
                if (Equipment && !previous.Equipment) return FeatureUnlock.Equipment;
                return FeatureUnlock.None;
            }
        }

        public bool Confirm(Diner game, DayService service)
        {
            if (!service.Completed || service.day != Shift || game.daysClosed != Shift - 1) return false;
            game.RecordDay(service);
            var feature = new TutorialProgress(game.daysClosed, unrestricted).NewFeature;
            game.pendingCounterUnlock = feature == FeatureUnlock.Fries || feature == FeatureUnlock.Drinks;
            return true;
        }

        public const float IdleSeconds = 3, WeakIdleSeconds = 10;
        public bool ShowHand => !unrestricted && Shift <= 3;

        public TutorialAction WeakAction(DayService s, float idle)
        {
            if (unrestricted || Shift < 4 || idle < WeakIdleSeconds || s.Ended || !s.AtCounter || s.Packing)
                return TutorialAction.None;
            var guest = s.queue[0];
            if (guest.drink && !guest.gotDrink && !s.Pouring && (!s.Filled || !s.AutoServe))
                return TutorialAction.Drink;
            if (guest.fries && !guest.gotFries)
            {
                if (s.Fries > 0) return s.AutoServe ? TutorialAction.None : TutorialAction.Serve;
                if (s.FryTime < 0) return TutorialAction.Slice;
                if (s.FryReady && !s.AutoTray) return TutorialAction.Take;
                return TutorialAction.None;
            }
            return s.CanPack && !s.AutoPack ? TutorialAction.Pack : TutorialAction.None;
        }

        public TutorialAction NextAction(DayService s, float idle)
        {
            if (!ShowHand || s.Ended || (Shift == 3 && idle < IdleSeconds)) return TutorialAction.None;
            if (s.Collecting) return TutorialAction.Collect;
            if (s.queue.Count == 0) return TutorialAction.None;
            var guest = s.queue[0];
            if (s.AtCounter && guest.fries && !guest.gotFries)
            {
                if (s.Fries > 0) return TutorialAction.Serve;
                if (s.FryTime < s.SliceTime) return TutorialAction.Slice;
                return s.FryReady ? TutorialAction.Take : TutorialAction.Wait;
            }
            if (Shift == 2 && idle < IdleSeconds) return TutorialAction.None;
            return s.AtCounter ? TutorialAction.Pack : TutorialAction.Swipe;
        }

        public static string Guide(TutorialAction action)
        {
            switch (action)
            {
                case TutorialAction.Collect: return "横向滑动，收取金币";
                case TutorialAction.Swipe: return "按数字顺序，一笔划过食材";
                case TutorialAction.Pack: return "长按打包按钮";
                case TutorialAction.Slice: return "长按土豆切条";
                case TutorialAction.Wait: return "薯条正在油炸…";
                case TutorialAction.Take: return "点击炸锅出锅";
                case TutorialAction.Serve: return "点击托盘送餐";
                default: return null;
            }
        }
    }
}
