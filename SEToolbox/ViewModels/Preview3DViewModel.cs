namespace SEToolbox.ViewModels
{
    using System.Windows.Media.Media3D;
    using SEToolbox.Services;
    using VRage.Game;

    public sealed class Preview3DViewModel : BaseViewModel
    {
        public Preview3DViewModel(BaseViewModel parentViewModel, MyObjectBuilder_CubeGrid grid)
            : base(parentViewModel)
        {
            PreviewModel = GridMeshBuilder.BuildCubeGridModel(grid);
            var bounds = GridMeshBuilder.ComputeGridBounds(grid);
            int blocks = grid?.CubeBlocks?.Count ?? 0;
            string name = string.IsNullOrWhiteSpace(grid?.DisplayName) ? "CubeGrid" : grid.DisplayName;
            HeaderText = $"{name} ({grid?.GridSizeEnum}) — {blocks:N0} blocks | " +
                         $"{bounds.SizeX:0.#}m × {bounds.SizeY:0.#}m × {bounds.SizeZ:0.#}m";
        }

        public Model3DGroup PreviewModel { get; }
        public string HeaderText { get; }
    }
}
