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
    [Serializable] public partial class Employee
    {
        public bool chef;
        public int skin;
    }
    [Serializable] public partial class Diner
    {
        public int level=1, coins;
        public const int StyleCount=5;
        public long savedAt;
        public bool[] menu;
        [NonSerialized] public Dish[] dishes;
        [NonSerialized] public Food[] foods;
        public List<Employee> roster = new List<Employee>();
        // Only the kitchen style from existing saves is used.
        public int[] floorStyles = new int[1];
        public void Bind(Dish[] recipes, Food[] ingredients)
        {
            Array.Resize(ref floorStyles,1);
            if(floorStyles[0]<0 || floorStyles[0]>=StyleCount)floorStyles[0]=0;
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
        }
    }
}
