using System;
using System.Collections.Generic;

namespace CosmicKitchen
{
    [Serializable] public class RecipeBook { public Dish[] rows; }
    [Serializable] public class Pantry { public Food[] rows; }
    [Serializable] public class Food
    {
        public string id, label, icon;
    }
    [Serializable] public class Portion
    {
        public string ingredientId;
        [NonSerialized] public int index;
    }
    [Serializable] public class Dish
    {
        public string id, label, icon;
        public int salePrice;
        public int daySalePrice, dayUnlockPrice;
        public Portion[] ingredients;
    }
    [Serializable] public partial class Diner
    {
        public int coins;
        public long savedAt;
        public bool[] menu;
        [NonSerialized] public Dish[] dishes;
        [NonSerialized] public Food[] foods;
        public List<Employee> roster = new List<Employee>();
        public void Bind(Dish[] recipes, Food[] ingredients)
        {
            if(roster==null)roster=new List<Employee>();
            dishes = recipes;
            foods = ingredients;
            foreach (var d in dishes)
            {
                foreach (var item in d.ingredients)
                {
                    item.index = Array.FindIndex(foods, f => f.id == item.ingredientId);
                    if(item.index<0)throw new ArgumentException("Unknown ingredient: "+item.ingredientId);
                }
            }
            Array.Resize(ref menu,dishes.Length);
            // Restore available recipes if an older catalog or incomplete save broke the floor.
            if(menuEditor && unlistedDishes!=null && ListedCount()<MinimumListed)
                unlistedDishes=null;
        }
    }
}
