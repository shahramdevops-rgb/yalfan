import { BagPhoto } from '../catalog/BagPhoto';
import type { ShownLine } from './lines';

/** How many of the bags stand in a label, in one row. */
const most = 4;

/** The bags bought, by their photos, in one row; told by the cart's own page to one who cannot see them. */
export function BoughtPhotos({ bought }: { bought: readonly ShownLine[] }) {
  const photos = bought.flatMap(({ pattern }) => pattern?.photos.slice(0, 1) ?? []).slice(0, most);
  return (
    photos.length > 0 && (
      <div aria-hidden="true" className="grid grid-cols-4 gap-2.5">
        {photos.map((photo) => (
          <BagPhoto
            key={photo.id}
            photo={photo}
            sizes="88px"
            alt=""
            className="block aspect-[4/5] w-full rounded-thumb bg-tint object-cover"
          />
        ))}
      </div>
    )
  );
}
