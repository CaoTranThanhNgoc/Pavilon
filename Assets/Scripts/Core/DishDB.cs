using System.Collections.Generic;
using UnityEngine;

namespace PanPastry
{
    public enum Cuisine { VN, West }

    /// Hàng trên dây chuyền. Raw = thùng thô do xe tải chở tới.
    public enum Ingredient { Egg, Meat, Milk, Flour, Veg, Wheat, Cheese, Sausage, Custard, Potato, Butter, Raw }

    public static class IngredientDB
    {
        /// Mọi loại hàng có thể nằm trong kho (kể cả thùng thô).
        public static readonly Ingredient[] All =
        {
            Ingredient.Egg, Ingredient.Meat, Ingredient.Milk, Ingredient.Flour, Ingredient.Veg, Ingredient.Wheat,
            Ingredient.Cheese, Ingredient.Sausage, Ingredient.Custard, Ingredient.Potato, Ingredient.Butter, Ingredient.Raw
        };

        static readonly string[] icons =
        {
            "Ingredient/37", "Ingredient/43", "Ingredient/22", "Ingredient/27", "Ingredient/35", "Ingredient/44",
            "Ingredient/15", "Food_fast/24", "Ingredient/40", "Ingredient/13", "Ingredient/39", "Objects_1/box_03"
        };
        static readonly Color[] colors =
        {
            new Color(1f, 0.92f, 0.6f), new Color(0.9f, 0.45f, 0.4f), new Color(0.9f, 0.95f, 1f), new Color(0.95f, 0.85f, 0.65f),
            new Color(0.5f, 0.85f, 0.4f), new Color(0.9f, 0.75f, 0.4f), new Color(1f, 0.7f, 0.3f), new Color(0.8f, 0.4f, 0.35f),
            new Color(1f, 0.85f, 0.55f), new Color(0.8f, 0.6f, 0.4f), new Color(1f, 0.85f, 0.4f), new Color(0.6f, 0.6f, 0.6f)
        };

        public static string Icon(Ingredient i) => icons[(int)i];
        public static Color Color(Ingredient i) => colors[(int)i];
        public static string Name(Ingredient i) => Loc.T("ing." + i);
    }

    /// Công thức quy đổi. Bậc 1 (máy sơ chế): thùng thô → nguyên liệu. Bậc 2 (máy chế biến): 1–2 nguyên liệu → hàng giá trị hơn.
    public class Recipe
    {
        public int id, tier;
        public Ingredient output;
        public int outCount;
        public Ingredient inA;
        public int inACount;
        public bool hasB;
        public Ingredient inB;
        public int inBCount;
        public float time;

        public string Name => Loc.T("ing." + output);
    }

    public static class RecipeDB
    {
        public static readonly List<Recipe> All = new List<Recipe>();

        static RecipeDB()
        {
            // Sơ chế: số thùng thô cần khác nhau theo loại (thịt tốn nhất, trứng/lúa mì rẻ nhất)
            // Nhiều đầu vào → 1 phần: 3 thùng thô mới ra 1 trứng...; nâng Sản lượng để ra ×2, ×4
            Add(1, Ingredient.Egg, 1, Ingredient.Raw, 3, 3f);
            Add(1, Ingredient.Milk, 1, Ingredient.Raw, 3, 3.5f);
            Add(1, Ingredient.Wheat, 1, Ingredient.Raw, 2, 3f);
            Add(1, Ingredient.Veg, 1, Ingredient.Raw, 3, 2.5f);
            Add(1, Ingredient.Potato, 1, Ingredient.Raw, 3, 2.5f);
            Add(1, Ingredient.Meat, 1, Ingredient.Raw, 4, 4.5f);
            Add(2, Ingredient.Flour, 1, Ingredient.Wheat, 2, 3f);
            Add(2, Ingredient.Butter, 1, Ingredient.Milk, 2, 4f);
            Add(2, Ingredient.Cheese, 1, Ingredient.Milk, 3, 5f);
            Add(2, Ingredient.Sausage, 1, Ingredient.Meat, 2, 5f);
            Add(2, Ingredient.Custard, 1, Ingredient.Milk, 1, 4f, Ingredient.Egg, 2);
        }

        static void Add(int tier, Ingredient output, int outCount, Ingredient a, int aCount, float time,
            Ingredient b = Ingredient.Raw, int bCount = 0)
        {
            All.Add(new Recipe
            {
                id = All.Count + 1, tier = tier, output = output, outCount = outCount, inA = a, inACount = aCount,
                hasB = bCount > 0, inB = b, inBCount = bCount, time = time
            });
        }

        public static List<Recipe> OfTier(int tier) => All.FindAll(r => r.tier == tier);
        public static Recipe Get(int id) => id >= 1 && id <= All.Count ? All[id - 1] : All[0];
        public static int IdOf(Ingredient output) => All.Find(r => r.output == output)?.id ?? 1;
    }

    public class DishDef
    {
        public string id;
        public Cuisine cuisine;
        public Ingredient ingredient;
        public float time;
        public double price;
        public int supplies;   // số đơn vị nguyên liệu tốn cho 1 món
        public double unlockCost;
        public string sprite;
        public int slot;       // vị trí quầy trong bếp

        public string NameKey => "dish." + id;
        public string Name => Loc.T(NameKey);
    }

    /// Thực đơn: mọi món đều nấu tại quầy đầu bếp. Tủ bánh / tủ nước chỉ để trang trí.
    public static class DishDB
    {
        public static readonly List<DishDef> All = new List<DishDef>();
        static readonly Dictionary<string, DishDef> byId = new Dictionary<string, DishDef>();

        static DishDB()
        {
            Add("fried_egg", Cuisine.West, Ingredient.Egg, 4, 8, 1, 0, "Food_fast/3");
            Add("banh_mi", Cuisine.VN, Ingredient.Flour, 5, 10, 1, 0, "Food_fast/2");
            Add("fries", Cuisine.West, Ingredient.Potato, 5, 12, 1, 400, "Food_fast/6");
            Add("goi_cuon", Cuisine.VN, Ingredient.Veg, 7, 20, 1, 1200, "Food_fast/22");
            Add("croissant", Cuisine.West, Ingredient.Butter, 6, 26, 1, 3000, "Food_diff/12");
            Add("banh_da_lon", Cuisine.VN, Ingredient.Flour, 7, 32, 1, 7000, "Food_Pastry/17");
            Add("burger", Cuisine.West, Ingredient.Meat, 9, 45, 1, 15000, "Food_fast/13");
            Add("pho", Cuisine.VN, Ingredient.Meat, 10, 60, 1, 35000, "Food_diff/23");
            Add("donut", Cuisine.West, Ingredient.Flour, 9, 80, 2, 80000, "Food_Pastry/5");
            Add("com_tam", Cuisine.VN, Ingredient.Meat, 12, 110, 2, 180000, "Food_diff/42");
            Add("pizza", Cuisine.West, Ingredient.Flour, 16, 180, 2, 450000, "Food_fast/39");
            Add("flan", Cuisine.VN, Ingredient.Custard, 12, 260, 1, 1000000, "Food_diff/25");
        }

        static void Add(string id, Cuisine c, Ingredient ing, float time, double price, int sup, double unlock, string sprite)
        {
            var def = new DishDef
            {
                id = id, cuisine = c, ingredient = ing, time = time, price = price, supplies = sup,
                unlockCost = unlock, sprite = sprite, slot = All.Count
            };
            All.Add(def);
            byId[id] = def;
        }

        public static DishDef Get(string id) => byId.TryGetValue(id, out var d) ? d : null;
    }
}
