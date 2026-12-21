namespace TokyoDominion.Municipality
{
    public static class MunicipalityLabels
    {
        public static readonly string[] RegionOrder =
        {
            MunicipalityData.RegionWards,
            MunicipalityData.RegionTama,
            MunicipalityData.RegionIslands,
        };

        public static string GetTypeLabel(string type)
        {
            switch (type)
            {
                case MunicipalityData.TypeWard: return "特別区";
                case MunicipalityData.TypeCity: return "市";
                case MunicipalityData.TypeTown: return "町";
                case MunicipalityData.TypeVillage: return "村";
                default: return type;
            }
        }

        public static string GetRegionLabel(string region)
        {
            switch (region)
            {
                case MunicipalityData.RegionWards: return "区部";
                case MunicipalityData.RegionTama: return "多摩";
                case MunicipalityData.RegionIslands: return "島しょ";
                default: return region;
            }
        }
    }
}
