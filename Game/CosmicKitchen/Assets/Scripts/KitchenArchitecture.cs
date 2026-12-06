using QFramework;

namespace CosmicKitchen
{
    public sealed class KitchenArchitecture : Architecture<KitchenArchitecture>
    {
        protected override void Init()
        {
            RegisterModel(new KitchenModel());
            RegisterSystem(new CounterSystem());
        }
    }

    internal sealed class KitchenModel : AbstractModel
    {
        public BindableProperty<bool> PlateInHand { get; } = new BindableProperty<bool>(false);

        protected override void OnInit() { }
    }

    internal sealed class CounterSystem : AbstractSystem
    {
        protected override void OnInit() { }

        public void Interact()
        {
            var plateInHand = this.GetModel<KitchenModel>().PlateInHand;
            plateInHand.Value = !plateInHand.Value;
        }
    }

    internal sealed class InteractWithCounterCommand : AbstractCommand
    {
        protected override void OnExecute()
        {
            this.GetSystem<CounterSystem>().Interact();
        }
    }
}
